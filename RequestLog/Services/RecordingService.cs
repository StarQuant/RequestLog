using Microsoft.Web.WebView2.Core;
using Newtonsoft.Json;
using RequestLog.Models;
using System.Security.Cryptography;
using System.Text;

namespace RequestLog.Services
{
    /// <summary>
    /// 录制服务
    /// </summary>
    public class RecordingService
    {
        private readonly DatabaseService _databaseService;
        private RecordingSession? _currentSession;
        private bool _isRecording = false;
        private CoreWebView2? _webView;

        public event EventHandler<RecordedAction>? ActionRecorded;
        public event EventHandler<RecordingSession>? RecordingStarted;
        public event EventHandler<RecordingSession>? RecordingStopped;

        public bool IsRecording => _isRecording;
        public RecordingSession? CurrentSession => _currentSession;

        public RecordingService(DatabaseService databaseService)
        {
            _databaseService = databaseService;
        }

        /// <summary>
        /// 初始化录制服务
        /// </summary>
        public async Task InitializeAsync(CoreWebView2 webView)
        {
            _webView = webView;
            await InjectRecordingScriptAsync();
            _webView.WebMessageReceived += OnWebMessageReceived;
            _webView.NavigationCompleted += OnNavigationCompleted;
            
            // 添加导航事件监控（包括重定向）
            _webView.NavigationStarting += OnNavigationStarting;
            _webView.DOMContentLoaded += OnDOMContentLoaded;
            _webView.DocumentTitleChanged += OnDocumentTitleChanged;
            
            // 启用网络监控
            await SetupNetworkMonitoringAsync();
        }

        /// <summary>
        /// 设置网络监控
        /// </summary>
        private Task SetupNetworkMonitoringAsync()
        {
            if (_webView == null) return Task.CompletedTask;

            // 启用DOM内容加载监控
            _webView.DOMContentLoaded += async (s, e) =>
            {
                if (_isRecording)
                {
                    await InjectNetworkMonitoringScriptAsync();
                }
            };
            
            return Task.CompletedTask;
        }

        /// <summary>
        /// 开始录制
        /// </summary>
        public async Task StartRecordingAsync(string sessionName, string description = "")
        {
            if (_isRecording) return;

            var baseUrl = _webView?.Source ?? "about:blank";
            _currentSession = await _databaseService.CreateSessionAsync(sessionName, description, baseUrl);

            _isRecording = true;
            await EnableRecordingAsync();
            
            // 记录导航操作
            if (!string.IsNullOrEmpty(baseUrl) && baseUrl != "about:blank")
            {
                await RecordNavigationAsync(baseUrl);
            }

            RecordingStarted?.Invoke(this, _currentSession);
        }

        /// <summary>
        /// 停止录制
        /// </summary>
        public async Task StopRecordingAsync()
        {
            if (!_isRecording || _currentSession == null) return;

            _isRecording = false;
            await DisableRecordingAsync();
            await _databaseService.CompleteSessionAsync(_currentSession.Id);
            
            RecordingStopped?.Invoke(this, _currentSession);
        }

        /// <summary>
        /// 注入录制脚本到页面
        /// </summary>
        private async Task InjectRecordingScriptAsync()
        {
            if (_webView == null) return;

            var script = @"
(function() {
    if (window.webAutomationRecorder) return;
    
    window.webAutomationRecorder = {
        isRecording: false,
        
        sendMessage: function(action) {
            if (!this.isRecording) return;
            try {
                window.chrome.webview.postMessage(JSON.stringify(action));
            } catch (e) {
                console.error('Failed to send message:', e);
            }
        },
        
        getElementInfo: function(element) {
            if (!element) return null;
            
            const rect = element.getBoundingClientRect();
            const computedStyle = window.getComputedStyle(element);
            
            return {
                tagName: element.tagName.toLowerCase(),
                id: element.id || '',
                className: element.className || '',
                textContent: (element.textContent || '').substring(0, 100).trim(),
                xpath: this.getXPath(element),
                cssSelector: this.getCssSelector(element),
                attributes: this.getAttributes(element),
                positionX: Math.round(rect.left + window.scrollX),
                positionY: Math.round(rect.top + window.scrollY),
                visible: rect.width > 0 && rect.height > 0 && computedStyle.visibility !== 'hidden'
            };
        },
        
        getXPath: function(element) {
            if (!element) return '';
            if (element.id !== '') {
                return 'id(""' + element.id + '"")';
            }
            if (element === document.body) {
                return '/html/body';
            }
            
            var ix = 0;
            var siblings = element.parentNode ? element.parentNode.childNodes : [];
            for (var i = 0; i < siblings.length; i++) {
                var sibling = siblings[i];
                if (sibling === element) {
                    var tagName = element.tagName.toLowerCase();
                    var parentXPath = this.getXPath(element.parentNode);
                    return parentXPath + '/' + tagName + '[' + (ix + 1) + ']';
                }
                if (sibling.nodeType === 1 && sibling.tagName === element.tagName) {
                    ix++;
                }
            }
            return '';
        },
        
        getCssSelector: function(element) {
            if (!element) return '';
            if (element.id) {
                return '#' + element.id;
            }
            
            var path = [];
            while (element && element.nodeType === Node.ELEMENT_NODE) {
                var selector = element.nodeName.toLowerCase();
                if (element.className) {
                    var classes = element.className.split(/\s+/).filter(c => c.length > 0);
                    if (classes.length > 0) {
                        selector += '.' + classes.join('.');
                    }
                }
                
                var parent = element.parentNode;
                if (parent) {
                    var siblings = Array.from(parent.children).filter(e => e.nodeName === element.nodeName);
                    if (siblings.length > 1) {
                        var index = siblings.indexOf(element) + 1;
                        selector += ':nth-of-type(' + index + ')';
                    }
                }
                
                path.unshift(selector);
                if (element.id) break;
                element = parent;
            }
            return path.join(' > ');
        },
        
        getAttributes: function(element) {
            const attrs = {};
            if (!element.attributes) return attrs;
            
            for (let attr of element.attributes) {
                if (attr.name !== 'class' && attr.name !== 'id') {
                    attrs[attr.name] = attr.value;
                }
            }
            return attrs;
        },
        
        startRecording: function() {
            if (this.isRecording) return;
            this.isRecording = true;
            this.setupEventListeners();
        },
        
        stopRecording: function() {
            if (!this.isRecording) return;
            this.isRecording = false;
            this.removeEventListeners();
        },
        
        setupEventListeners: function() {
            this.clickHandler = this.handleClick.bind(this);
            this.inputHandler = this.handleInput.bind(this);
            this.changeHandler = this.handleChange.bind(this);
            this.keyHandler = this.handleKeyDown.bind(this);
            this.scrollHandler = this.throttle(this.handleScroll.bind(this), 500);
            this.mouseHandler = this.handleMouseMove.bind(this);
            
            document.addEventListener('click', this.clickHandler, true);
            document.addEventListener('input', this.inputHandler, true);
            document.addEventListener('change', this.changeHandler, true);
            document.addEventListener('keydown', this.keyHandler, true);
            window.addEventListener('scroll', this.scrollHandler, true);
            document.addEventListener('mouseover', this.mouseHandler, true);
        },
        
        removeEventListeners: function() {
            document.removeEventListener('click', this.clickHandler, true);
            document.removeEventListener('input', this.inputHandler, true);
            document.removeEventListener('change', this.changeHandler, true);
            document.removeEventListener('keydown', this.keyHandler, true);
            window.removeEventListener('scroll', this.scrollHandler, true);
            document.removeEventListener('mouseover', this.mouseHandler, true);
        },
        
        handleClick: function(event) {
            const elementInfo = this.getElementInfo(event.target);
            if (!elementInfo) return;
            
            // 检查是否是新标签页链接
            let target = event.target;
            let isNewTab = false;
            let targetUrl = '';
            
            // 向上查找链接元素
            while (target && target !== document) {
                if (target.tagName && target.tagName.toLowerCase() === 'a') {
                    isNewTab = target.target === '_blank' || target.getAttribute('target') === '_blank';
                    targetUrl = target.href || target.getAttribute('href') || '';
                    break;
                }
                target = target.parentElement;
            }
            
            this.sendMessage({
                type: 'Click',
                element: elementInfo,
                url: window.location.href,
                pageTitle: document.title,
                timestamp: new Date().toISOString(),
                isNewTab: isNewTab,
                targetUrl: targetUrl
            });
        },
        
        handleInput: function(event) {
            const elementInfo = this.getElementInfo(event.target);
            if (!elementInfo) return;
            
            this.sendMessage({
                type: 'Input',
                element: elementInfo,
                value: event.target.value || '',
                url: window.location.href,
                pageTitle: document.title,
                timestamp: new Date().toISOString()
            });
        },
        
        handleChange: function(event) {
            if (event.target.tagName.toLowerCase() === 'select') {
                const elementInfo = this.getElementInfo(event.target);
                if (!elementInfo) return;
                
                this.sendMessage({
                    type: 'Select',
                    element: elementInfo,
                    value: event.target.value || '',
                    url: window.location.href,
                    pageTitle: document.title,
                    timestamp: new Date().toISOString()
                });
            }
        },
        
        handleKeyDown: function(event) {
            if (event.key === 'Enter' || event.key === 'Tab') {
                const elementInfo = this.getElementInfo(event.target);
                if (!elementInfo) return;
                
                this.sendMessage({
                    type: 'KeyPress',
                    element: elementInfo,
                    value: event.key,
                    url: window.location.href,
                    pageTitle: document.title,
                    timestamp: new Date().toISOString()
                });
            }
        },
        
        handleScroll: function() {
            this.sendMessage({
                type: 'Scroll',
                value: JSON.stringify({
                    x: window.pageXOffset,
                    y: window.pageYOffset
                }),
                url: window.location.href,
                pageTitle: document.title,
                timestamp: new Date().toISOString()
            });
        },
        
        handleMouseMove: function(event) {
            // 简单的悬停检测
            if (event.target.tagName.toLowerCase() === 'a' || 
                event.target.tagName.toLowerCase() === 'button') {
                
                const elementInfo = this.getElementInfo(event.target);
                if (!elementInfo) return;
                
                this.sendMessage({
                    type: 'Hover',
                    element: elementInfo,
                    url: window.location.href,
                    pageTitle: document.title,
                    timestamp: new Date().toISOString()
                });
            }
        },
        
        throttle: function(func, wait) {
            let timeout;
            return function executedFunction(...args) {
                const later = () => {
                    clearTimeout(timeout);
                    func(...args);
                };
                clearTimeout(timeout);
                timeout = setTimeout(later, wait);
            };
        }
    };
})();";

            await _webView.AddScriptToExecuteOnDocumentCreatedAsync(script);
        }

        /// <summary>
        /// 注入网络监控脚本
        /// </summary>
        private async Task InjectNetworkMonitoringScriptAsync()
        {
            if (_webView == null) return;

            var networkScript = @"
(function() {
    // 监控 XMLHttpRequest
    const originalXHR = window.XMLHttpRequest;
    window.XMLHttpRequest = function() {
        const xhr = new originalXHR();
        const startTime = Date.now();
        
        // 保存原始方法
        const originalOpen = xhr.open;
        const originalSend = xhr.send;
        const originalSetRequestHeader = xhr.setRequestHeader;
        
        let method, url, requestHeaders = {}, requestBody = '';
        
        xhr.open = function(m, u, async, user, password) {
            method = m;
            url = u;
            return originalOpen.apply(this, arguments);
        };
        
        xhr.setRequestHeader = function(header, value) {
            requestHeaders[header] = value;
            return originalSetRequestHeader.apply(this, arguments);
        };
        
        xhr.send = function(body) {
            requestBody = body || '';
            
            xhr.addEventListener('loadend', function() {
                const endTime = Date.now();
                const duration = endTime - startTime;
                
                // 获取响应头
                const responseHeaders = {};
                try {
                    const headerStr = xhr.getAllResponseHeaders();
                    if (headerStr) {
                        headerStr.split('\r\n').forEach(line => {
                            const parts = line.split(': ');
                            if (parts.length === 2) {
                                responseHeaders[parts[0]] = parts[1];
                            }
                        });
                    }
                } catch (e) {}
                
                // 发送网络请求信息
                if (window.webAutomationRecorder && window.webAutomationRecorder.isRecording) {
                    window.webAutomationRecorder.sendMessage({
                        type: 'NetworkRequest',
                        method: method,
                        url: url,
                        statusCode: xhr.status,
                        statusText: xhr.statusText,
                        requestHeaders: JSON.stringify(requestHeaders),
                        responseHeaders: JSON.stringify(responseHeaders),
                        requestBody: requestBody,
                        responseBody: xhr.responseText || '',
                        contentType: xhr.getResponseHeader('Content-Type') || '',
                        contentLength: xhr.getResponseHeader('Content-Length') || 0,
                        duration: duration,
                        initiatorType: 'xhr',
                        timestamp: new Date().toISOString()
                    });
                }
            });
            
            return originalSend.apply(this, arguments);
        };
        
        return xhr;
    };
    
    // 监控 Fetch API
    const originalFetch = window.fetch;
    window.fetch = function(input, init) {
        const startTime = Date.now();
        const url = typeof input === 'string' ? input : input.url;
        const method = (init && init.method) || 'GET';
        const requestHeaders = {};
        const requestBody = (init && init.body) || '';
        
        // 提取请求头
        if (init && init.headers) {
            if (init.headers instanceof Headers) {
                for (let [key, value] of init.headers.entries()) {
                    requestHeaders[key] = value;
                }
            } else if (typeof init.headers === 'object') {
                Object.assign(requestHeaders, init.headers);
            }
        }
        
        return originalFetch.apply(this, arguments).then(response => {
            const endTime = Date.now();
            const duration = endTime - startTime;
            
            // 获取响应头
            const responseHeaders = {};
            for (let [key, value] of response.headers.entries()) {
                responseHeaders[key] = value;
            }
            
            // 克隆响应以读取body
            const responseClone = response.clone();
            responseClone.text().then(responseBody => {
                // 发送网络请求信息
                if (window.webAutomationRecorder && window.webAutomationRecorder.isRecording) {
                    window.webAutomationRecorder.sendMessage({
                        type: 'NetworkRequest',
                        method: method,
                        url: url,
                        statusCode: response.status,
                        statusText: response.statusText,
                        requestHeaders: JSON.stringify(requestHeaders),
                        responseHeaders: JSON.stringify(responseHeaders),
                        requestBody: requestBody,
                        responseBody: responseBody,
                        contentType: response.headers.get('Content-Type') || '',
                        contentLength: response.headers.get('Content-Length') || 0,
                        duration: duration,
                        initiatorType: 'fetch',
                        timestamp: new Date().toISOString()
                    });
                }
            }).catch(() => {
                // 如果无法读取响应体，仍然记录请求信息
                if (window.webAutomationRecorder && window.webAutomationRecorder.isRecording) {
                    window.webAutomationRecorder.sendMessage({
                        type: 'NetworkRequest',
                        method: method,
                        url: url,
                        statusCode: response.status,
                        statusText: response.statusText,
                        requestHeaders: JSON.stringify(requestHeaders),
                        responseHeaders: JSON.stringify(responseHeaders),
                        requestBody: requestBody,
                        responseBody: '',
                        contentType: response.headers.get('Content-Type') || '',
                        contentLength: response.headers.get('Content-Length') || 0,
                        duration: duration,
                        initiatorType: 'fetch',
                        timestamp: new Date().toISOString()
                    });
                }
            });
            
            return response;
        });
    };
})();";

            await _webView.ExecuteScriptAsync(networkScript);
        }

        /// <summary>
        /// 启用录制
        /// </summary>
        private async Task EnableRecordingAsync()
        {
            if (_webView == null) return;
            await _webView.ExecuteScriptAsync("window.webAutomationRecorder?.startRecording();");
            await InjectNetworkMonitoringScriptAsync();
        }

        /// <summary>
        /// 禁用录制
        /// </summary>
        private async Task DisableRecordingAsync()
        {
            if (_webView == null) return;
            await _webView.ExecuteScriptAsync("window.webAutomationRecorder?.stopRecording();");
        }

        /// <summary>
        /// 处理导航完成事件
        /// </summary>
        /// <summary>
        /// 页面导航开始事件（捕获重定向起始）
        /// </summary>
        private async void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
        {
            if (_isRecording && _currentSession != null)
            {
                var isRedirect = e.IsRedirected;
                var isUserInitiated = e.IsUserInitiated;
                
                var navigationAction = new RecordedAction
                {
                    SessionId = _currentSession.Id,
                    ActionType = ActionType.NavigateTo,
                    Url = e.Uri,
                    PageTitle = await GetPageTitleAsync(),
                    Timestamp = DateTime.Now,
                    Description = isRedirect ? 
                        $"重定向到: {e.Uri}" : 
                        isUserInitiated ? 
                            $"用户导航到: {e.Uri}" : 
                            $"程序导航到: {e.Uri}",
                    Value = isRedirect ? "redirect" : isUserInitiated ? "user" : "programmatic",
                    SequenceOrder = _currentSession.ActionCount + 1
                };

                await _databaseService.AddActionAsync(navigationAction);
                ActionRecorded?.Invoke(this, navigationAction);
            }
        }

        private async void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (_isRecording && _currentSession != null)
            {
                // 重新注入脚本到新页面
                if (e.IsSuccess && _webView != null)
                {
                    await RecordNavigationAsync(_webView.Source);
                    await InjectRecordingScriptAsync();
                    await EnableRecordingAsync();
                }
                
                // 记录导航完成状态
                var completedAction = new RecordedAction
                {
                    SessionId = _currentSession.Id,
                    ActionType = ActionType.NavigateTo,
                    Url = _webView?.Source ?? "Unknown",
                    PageTitle = await GetPageTitleAsync(),
                    Timestamp = DateTime.Now,
                    Description = e.IsSuccess ? 
                        $"成功加载: {_webView?.Source}" : 
                        $"加载失败: {_webView?.Source} (错误: {e.WebErrorStatus})",
                    Value = e.IsSuccess ? "success" : $"error_{e.WebErrorStatus}",
                    SequenceOrder = _currentSession.ActionCount + 1
                };

                await _databaseService.AddActionAsync(completedAction);
                ActionRecorded?.Invoke(this, completedAction);
            }
        }

        /// <summary>
        /// DOM内容加载完成事件
        /// </summary>
        private async void OnDOMContentLoaded(object? sender, CoreWebView2DOMContentLoadedEventArgs e)
        {
            if (_isRecording && _currentSession != null)
            {
                // 确保脚本注入
                await InjectNetworkMonitoringScriptAsync();
            }
        }

        /// <summary>
        /// 页面标题变化事件
        /// </summary>
        private async void OnDocumentTitleChanged(object? sender, object e)
        {
            if (_isRecording && _currentSession != null)
            {
                var titleAction = new RecordedAction
                {
                    SessionId = _currentSession.Id,
                    ActionType = ActionType.NavigateTo,
                    Url = _webView?.Source ?? "Unknown",
                    PageTitle = await GetPageTitleAsync(),
                    Timestamp = DateTime.Now,
                    Description = $"页面标题变更: {await GetPageTitleAsync()}",
                    Value = "title_changed",
                    SequenceOrder = _currentSession.ActionCount + 1
                };

                await _databaseService.AddActionAsync(titleAction);
                ActionRecorded?.Invoke(this, titleAction);
            }
        }

        /// <summary>
        /// 记录导航操作
        /// </summary>
        private async Task RecordNavigationAsync(string url)
        {
            if (_currentSession == null) return;

            var action = new RecordedAction
            {
                SessionId = _currentSession.Id,
                ActionType = ActionType.NavigateTo,
                Url = url,
                PageTitle = await GetPageTitleAsync(),
                Description = $"导航到: {url}",
                Timestamp = DateTime.Now
            };

            await _databaseService.AddActionAsync(action);
            ActionRecorded?.Invoke(this, action);
        }

        /// <summary>
        /// 记录新标签页打开操作
        /// </summary>
        public async Task RecordNewTabOpenAsync(string url, string description)
        {
            if (_currentSession == null || !_isRecording) return;

            var action = new RecordedAction
            {
                SessionId = _currentSession.Id,
                ActionType = ActionType.Click, // 新标签页通常由点击触发
                Url = url,
                PageTitle = await GetPageTitleAsync(),
                Description = $"新标签页链接: {description}",
                Value = "new_tab",
                Timestamp = DateTime.Now,
                SequenceOrder = _currentSession.ActionCount + 1
            };

            await _databaseService.AddActionAsync(action);
            ActionRecorded?.Invoke(this, action);
        }

        /// <summary>
        /// 获取页面标题
        /// </summary>
        private async Task<string> GetPageTitleAsync()
        {
            try
            {
                if (_webView == null) return string.Empty;
                var result = await _webView.ExecuteScriptAsync("document.title");
                return JsonConvert.DeserializeObject<string>(result) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// 处理来自网页的消息
        /// </summary>
        private async void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!_isRecording || _currentSession == null) return;

            try
            {
                var messageData = JsonConvert.DeserializeObject<dynamic>(e.TryGetWebMessageAsString());
                if (messageData == null) return;

                var messageType = messageData.type.ToString();
                
                // 处理网络请求
                if (messageType == "NetworkRequest")
                {
                    await HandleNetworkRequestAsync(messageData);
                    return;
                }

                var actionType = Enum.Parse<ActionType>(messageType);
                var timestamp = DateTime.Parse(messageData.timestamp?.ToString() ?? DateTime.Now.ToString());

                var action = new RecordedAction
                {
                    SessionId = _currentSession.Id,
                    ActionType = actionType,
                    Url = messageData.url?.ToString() ?? string.Empty,
                    PageTitle = messageData.pageTitle?.ToString() ?? string.Empty,
                    Value = messageData.value?.ToString() ?? string.Empty,
                    Timestamp = timestamp
                };

                // 处理新标签页链接信息
                if (messageData.isNewTab != null && (bool)messageData.isNewTab)
                {
                    var targetUrl = messageData.targetUrl?.ToString() ?? string.Empty;
                    action.Description = $"点击新标签页链接: {targetUrl}";
                    action.Value = $"new_tab:{targetUrl}";
                }

                // 处理元素信息
                if (messageData.element != null)
                {
                    var elementData = messageData.element;
                    var elementInfo = new ElementInfo
                    {
                        TagName = elementData.tagName?.ToString() ?? string.Empty,
                        ElementId = elementData.id?.ToString() ?? string.Empty,
                        ClassName = elementData.className?.ToString() ?? string.Empty,
                        TextContent = elementData.textContent?.ToString() ?? string.Empty,
                        CssSelector = elementData.cssSelector?.ToString() ?? string.Empty,
                        XPath = elementData.xpath?.ToString() ?? string.Empty,
                        PositionX = elementData.positionX != null ? (int?)elementData.positionX : null,
                        PositionY = elementData.positionY != null ? (int?)elementData.positionY : null,
                        AttributesJson = JsonConvert.SerializeObject(elementData.attributes ?? new { })
                    };

                    var savedElementInfo = await _databaseService.FindOrCreateElementInfoAsync(elementInfo);
                    action.ElementInfoId = savedElementInfo.Id;
                }

                var savedElementInfoForDesc = action.ElementInfoId.HasValue ? 
                    await _databaseService.GetElementInfoAsync(action.ElementInfoId.Value) : null;
                action.Description = GenerateActionDescription(action, savedElementInfoForDesc);

                await _databaseService.AddActionAsync(action);
                ActionRecorded?.Invoke(this, action);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Recording error: {ex.Message}");
            }
        }

        /// <summary>
        /// 处理网络请求消息
        /// </summary>
        private async Task HandleNetworkRequestAsync(dynamic messageData)
        {
            if (_currentSession == null) return;

            try
            {
                var networkRequest = new NetworkRequest
                {
                    SessionId = _currentSession.Id,
                    Method = messageData.method?.ToString() ?? "GET",
                    Url = messageData.url?.ToString() ?? string.Empty,
                    StatusCode = (int)(messageData.statusCode ?? 0),
                    StatusText = messageData.statusText?.ToString() ?? string.Empty,
                    RequestHeaders = messageData.requestHeaders?.ToString() ?? "{}",
                    ResponseHeaders = messageData.responseHeaders?.ToString() ?? "{}",
                    RequestBody = messageData.requestBody?.ToString() ?? string.Empty,
                    ResponseBody = messageData.responseBody?.ToString() ?? string.Empty,
                    ContentType = messageData.contentType?.ToString() ?? string.Empty,
                    ContentLength = (long)(messageData.contentLength ?? 0),
                    Duration = (int)(messageData.duration ?? 0),
                    InitiatorType = messageData.initiatorType?.ToString() ?? "unknown",
                    Timestamp = DateTime.Parse(messageData.timestamp?.ToString() ?? DateTime.Now.ToString())
                };

                await _databaseService.AddNetworkRequestAsync(networkRequest);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Network request recording error: {ex.Message}");
            }
        }

        /// <summary>
        /// 生成操作描述
        /// </summary>
        private string GenerateActionDescription(RecordedAction action, ElementInfo? elementInfo)
        {
            var elementDesc = "";
            if (elementInfo != null)
            {
                if (!string.IsNullOrEmpty(elementInfo.ElementId))
                    elementDesc = $"#{elementInfo.ElementId}";
                else if (!string.IsNullOrEmpty(elementInfo.TextContent))
                    elementDesc = $"'{elementInfo.TextContent}'";
                else
                    elementDesc = elementInfo.TagName;
            }

            return action.ActionType switch
            {
                ActionType.Click => $"点击 {elementDesc}",
                ActionType.Input => $"在 {elementDesc} 中输入: {action.Value}",
                ActionType.Select => $"在 {elementDesc} 中选择: {action.Value}",
                ActionType.NavigateTo => $"导航到: {action.Url}",
                ActionType.Scroll => "页面滚动",
                ActionType.KeyPress => $"在 {elementDesc} 按下: {action.Value}",
                ActionType.Hover => $"悬停在 {elementDesc}",
                _ => action.ActionType.ToString()
            };
        }
    }
}