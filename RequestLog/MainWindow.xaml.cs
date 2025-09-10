using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using RequestLog.Models;
using RequestLog.Services;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RequestLog
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private DatabaseService _databaseService = null!;
        private RecordingService _recordingService = null!;
        private ObservableCollection<RecordingSession> _sessions = null!;
        private ObservableCollection<RecordedAction> _actions = null!;
        private ObservableCollection<NetworkRequest> _networkRequests = null!;
        private RecordingSession? _selectedSession;
        private RecordedAction? _selectedAction;
        private NetworkRequest? _selectedNetworkRequest;

        public MainWindow()
        {
            InitializeComponent();
            InitializeServices();
            InitializeUI();
        }

        private async void InitializeServices()
        {
            try
            {
                _databaseService = new DatabaseService();
                await _databaseService.InitializeAsync();
                
                _recordingService = new RecordingService(_databaseService);
                
                // 订阅录制服务事件
                _recordingService.ActionRecorded += OnActionRecorded;
                _recordingService.RecordingStarted += OnRecordingStarted;
                _recordingService.RecordingStopped += OnRecordingStopped;

                // 初始化WebView2
                await InitializeWebView();
                
                // 加载会话数据
                await LoadSessionsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"初始化失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void InitializeUI()
        {
            _sessions = new ObservableCollection<RecordingSession>();
            _actions = new ObservableCollection<RecordedAction>();
            _networkRequests = new ObservableCollection<NetworkRequest>();
            
            SessionsListView.ItemsSource = _sessions;
            ActionsListView.ItemsSource = _actions;
            NetworkRequestsListView.ItemsSource = _networkRequests;
            
            // 初始化操作类型筛选
            ActionTypeFilterCombo.Items.Add("全部");
            foreach (ActionType actionType in Enum.GetValues<ActionType>())
            {
                ActionTypeFilterCombo.Items.Add(actionType.ToString());
            }
            ActionTypeFilterCombo.SelectedIndex = 0;

            // 初始化网络请求筛选
            MethodFilterCombo.Items.Add("全部");
            MethodFilterCombo.Items.Add("GET");
            MethodFilterCombo.Items.Add("POST");
            MethodFilterCombo.Items.Add("PUT");
            MethodFilterCombo.Items.Add("DELETE");
            MethodFilterCombo.Items.Add("PATCH");
            MethodFilterCombo.SelectedIndex = 0;

            StatusCodeFilterCombo.Items.Add("全部");
            StatusCodeFilterCombo.Items.Add("2xx 成功");
            StatusCodeFilterCombo.Items.Add("3xx 重定向");
            StatusCodeFilterCombo.Items.Add("4xx 客户端错误");
            StatusCodeFilterCombo.Items.Add("5xx 服务器错误");
            StatusCodeFilterCombo.SelectedIndex = 0;
        }

        private async Task InitializeWebView()
        {
            try
            {
                // 设置WebView2用户数据目录到exe同目录
                var exeDirectory = AppDomain.CurrentDomain.BaseDirectory;
                var webViewDataDirectory = Path.Combine(exeDirectory, "WebView2Data");
                Directory.CreateDirectory(webViewDataDirectory);
                
                var env = await CoreWebView2Environment.CreateAsync(null, webViewDataDirectory);
                await webView.EnsureCoreWebView2Async(env);
                
                // 配置HTTPS和证书处理
                await ConfigureHttpsSettingsAsync();
                
                await _recordingService.InitializeAsync(webView.CoreWebView2);
                
                // 监听导航事件
                webView.CoreWebView2.NavigationCompleted += (s, e) =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        UrlTextBox.Text = webView.CoreWebView2.Source;
                        StatusTextBlock.Text = $"已导航到: {webView.CoreWebView2.Source}";
                    });
                };
                
                // 监听证书错误事件
                webView.CoreWebView2.ServerCertificateErrorDetected += OnServerCertificateErrorDetected;
                
                // 监听权限请求事件
                webView.CoreWebView2.PermissionRequested += OnPermissionRequested;
                
                // 监听新窗口请求事件（处理target="_blank"链接）
                webView.CoreWebView2.NewWindowRequested += OnNewWindowRequested;
                
                // 导航到默认页面
                webView.CoreWebView2.Navigate(UrlTextBox.Text);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"初始化WebView2失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 配置HTTPS和安全设置
        /// </summary>
        private async Task ConfigureHttpsSettingsAsync()
        {
            try
            {
                // 配置基本的WebView2设置
                var settings = webView.CoreWebView2.Settings;
                
                // 启用JavaScript（录制需要）
                settings.IsScriptEnabled = true;
                
                // 允许密码保存（方便用户使用）
                settings.IsPasswordAutosaveEnabled = true;
                settings.IsGeneralAutofillEnabled = true;
                
                // 设置网络请求过滤器以捕获请求
                webView.CoreWebView2.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                
                StatusTextBlock.Text = "WebView2 HTTPS配置完成";
                await Task.CompletedTask; // 保持异步方法
            }
            catch (Exception ex)
            {
                StatusTextBlock.Text = $"HTTPS配置警告: {ex.Message}";
            }
        }

        /// <summary>
        /// 处理服务器证书错误
        /// </summary>
        private void OnServerCertificateErrorDetected(object? sender, CoreWebView2ServerCertificateErrorDetectedEventArgs e)
        {
            // 记录证书错误但允许继续（用于开发和测试环境）
            var result = MessageBox.Show(
                $"检测到SSL证书问题:\n" +
                $"URL: {e.RequestUri}\n" +
                $"错误: {e.ErrorStatus}\n\n" +
                $"是否继续访问此网站？\n" +
                $"(生产环境请谨慎选择)",
                "SSL证书警告",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                e.Action = CoreWebView2ServerCertificateErrorAction.AlwaysAllow;
                StatusTextBlock.Text = $"已允许访问存在证书问题的网站: {e.RequestUri}";
            }
            else
            {
                e.Action = CoreWebView2ServerCertificateErrorAction.Cancel;
                StatusTextBlock.Text = $"已取消访问存在证书问题的网站: {e.RequestUri}";
            }
        }

        /// <summary>
        /// 处理权限请求（如位置、通知等）
        /// </summary>
        private void OnPermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
        {
            // 根据权限类型自动处理
            switch (e.PermissionKind)
            {
                case CoreWebView2PermissionKind.Microphone:
                case CoreWebView2PermissionKind.Camera:
                case CoreWebView2PermissionKind.Geolocation:
                    // 这些权限通常用于现代web应用
                    e.State = CoreWebView2PermissionState.Allow;
                    StatusTextBlock.Text = $"已允许 {e.PermissionKind} 权限";
                    break;
                    
                case CoreWebView2PermissionKind.Notifications:
                    // 通知权限可能会干扰录制
                    e.State = CoreWebView2PermissionState.Deny;
                    StatusTextBlock.Text = $"已拒绝 {e.PermissionKind} 权限";
                    break;
                    
                default:
                    // 其他权限询问用户
                    var result = MessageBox.Show(
                        $"网站请求 {e.PermissionKind} 权限，是否允许？",
                        "权限请求",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    
                    e.State = result == MessageBoxResult.Yes ? 
                        CoreWebView2PermissionState.Allow : 
                        CoreWebView2PermissionState.Deny;
                    break;
            }
        }

        /// <summary>
        /// 处理新窗口请求（target="_blank"链接）
        /// </summary>
        private async void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            try
            {
                // 取消默认的新窗口行为
                e.Handled = true;
                
                // 记录新标签页打开操作
                if (_recordingService.IsRecording)
                {
                    await _recordingService.RecordNewTabOpenAsync(e.Uri, "用户点击新标签页链接");
                }
                
                // 在当前窗口中导航到新URL
                if (webView.CoreWebView2 != null)
                {
                    // 询问用户是否要在当前窗口打开链接
                    var result = MessageBox.Show(
                        $"检测到新标签页链接:\n{e.Uri}\n\n是否在当前窗口中打开？\n（选择\"否\"将忽略此链接）",
                        "新标签页链接",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    
                    if (result == MessageBoxResult.Yes)
                    {
                        webView.CoreWebView2.Navigate(e.Uri);
                        StatusTextBlock.Text = $"正在打开新标签页链接: {e.Uri}";
                    }
                    else
                    {
                        StatusTextBlock.Text = $"已忽略新标签页链接: {e.Uri}";
                    }
                }
            }
            catch (Exception ex)
            {
                StatusTextBlock.Text = $"处理新窗口请求失败: {ex.Message}";
            }
        }

        #region 录制控制

        private async void StartRecording_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sessionName = SessionNameTextBox.Text.Trim();
                if (string.IsNullOrEmpty(sessionName))
                {
                    sessionName = $"录制会话_{DateTime.Now:yyyyMMdd_HHmmss}";
                }

                var description = SessionDescTextBox.Text.Trim();
                await _recordingService.StartRecordingAsync(sessionName, description);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"开始录制失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void StopRecording_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await _recordingService.StopRecordingAsync();
                await LoadSessionsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"停止录制失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void NewSession_Click(object sender, RoutedEventArgs e)
        {
            SessionNameTextBox.Text = $"新录制会话_{DateTime.Now:MMdd_HHmm}";
            SessionDescTextBox.Text = "";
            DataTabControl.SelectedIndex = 0; // 切换到会话管理标签
        }

        #endregion

        #region 导航控制

        private async void Navigate_Click(object sender, RoutedEventArgs e)
        {
            await NavigateToUrl();
        }

        private async void UrlTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await NavigateToUrl();
            }
        }

        private async Task NavigateToUrl()
        {
            try
            {
                var url = UrlTextBox.Text.Trim();
                if (!Uri.IsWellFormedUriString(url, UriKind.Absolute))
                {
                    if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                    {
                        url = "https://" + url;
                    }
                }

                if (webView.CoreWebView2 != null)
                {
                    webView.CoreWebView2.Navigate(url);
                    StatusTextBlock.Text = $"正在导航到: {url}";
                }
                
                await Task.CompletedTask; // 消除警告
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导航失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region 会话管理

        private async Task LoadSessionsAsync()
        {
            try
            {
                var sessions = await _databaseService.GetSessionsAsync();
                _sessions.Clear();
                foreach (var session in sessions)
                {
                    _sessions.Add(session);
                }
            }
            catch (Exception ex)
            {
                StatusTextBlock.Text = $"加载会话失败: {ex.Message}";
            }
        }

        private async void RefreshSessions_Click(object sender, RoutedEventArgs e)
        {
            await LoadSessionsAsync();
        }

        private async void DeleteSession_Click(object sender, RoutedEventArgs e)
        {
            if (SessionsListView.SelectedItem is RecordingSession selectedSession)
            {
                var result = MessageBox.Show(
                    $"确定要删除会话 '{selectedSession.Name}' 吗？\n这将同时删除所有相关的操作记录和网络请求（共 {selectedSession.ActionCount} 个操作 + {selectedSession.NetworkRequestCount} 个网络请求）。",
                    "确认删除",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        await _databaseService.DeleteSessionAsync(selectedSession.Id);
                        await LoadSessionsAsync();
                        _actions.Clear();
                        _networkRequests.Clear();
                        StatusTextBlock.Text = $"已删除会话: {selectedSession.Name}";
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"删除会话失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            else
            {
                MessageBox.Show("请先选择要删除的会话", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void SessionsListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SessionsListView.SelectedItem is RecordingSession selectedSession)
            {
                _selectedSession = selectedSession;
                await LoadSessionActionsAsync(selectedSession.Id);
                await LoadSessionNetworkRequestsAsync(selectedSession.Id);
                DataTabControl.SelectedIndex = 1; // 切换到操作历史标签
            }
        }

        #endregion

        #region 操作管理

        private async Task LoadSessionActionsAsync(Guid sessionId)
        {
            try
            {
                var actions = await _databaseService.GetSessionActionsAsync(sessionId);
                _actions.Clear();
                foreach (var action in actions)
                {
                    _actions.Add(action);
                }
                
                StatusTextBlock.Text = $"已加载 {actions.Count} 个操作";
            }
            catch (Exception ex)
            {
                StatusTextBlock.Text = $"加载操作失败: {ex.Message}";
            }
        }

        private async void FilterActions(object sender, EventArgs e)
        {
            if (_selectedSession == null) return;

            try
            {
                ActionType? actionType = null;
                if (ActionTypeFilterCombo.SelectedIndex > 0)
                {
                    actionType = Enum.Parse<ActionType>(ActionTypeFilterCombo.SelectedItem.ToString()!);
                }

                var urlFilter = UrlFilterTextBox.Text.Trim();
                if (string.IsNullOrEmpty(urlFilter)) urlFilter = null;

                var actions = await _databaseService.SearchActionsAsync(
                    _selectedSession.Id, actionType, urlFilter);
                
                _actions.Clear();
                foreach (var action in actions)
                {
                    _actions.Add(action);
                }
            }
            catch (Exception ex)
            {
                StatusTextBlock.Text = $"筛选操作失败: {ex.Message}";
            }
        }

        private void ClearFilter_Click(object sender, RoutedEventArgs e)
        {
            ActionTypeFilterCombo.SelectedIndex = 0;
            UrlFilterTextBox.Text = "";
        }

        private void CopyAction_Click(object sender, RoutedEventArgs e)
        {
            if (ActionsListView.SelectedItem is RecordedAction selectedAction)
            {
                var actionInfo = $"{selectedAction.GetDisplayName()}: {selectedAction.Description}\n" +
                               $"时间: {selectedAction.Timestamp:yyyy-MM-dd HH:mm:ss}\n" +
                               $"URL: {selectedAction.Url}\n" +
                               $"选择器: {selectedAction.GetElementSelector()}";
                
                Clipboard.SetText(actionInfo);
                StatusTextBlock.Text = "操作信息已复制到剪贴板";
            }
            else
            {
                MessageBox.Show("请先选择要复制的操作", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void DeleteAction_Click(object sender, RoutedEventArgs e)
        {
            if (ActionsListView.SelectedItem is RecordedAction selectedAction)
            {
                var result = MessageBox.Show(
                    $"确定要删除这个操作吗？\n{selectedAction.Description}",
                    "确认删除",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        await _databaseService.DeleteActionAsync(selectedAction.Id);
                        _actions.Remove(selectedAction);
                        StatusTextBlock.Text = "操作已删除";
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"删除操作失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            else
            {
                MessageBox.Show("请先选择要删除的操作", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void ActionsListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ActionsListView.SelectedItem is RecordedAction selectedAction)
            {
                _selectedAction = selectedAction;
                ShowActionDetails(selectedAction);
                DataTabControl.SelectedIndex = 2; // 切换到操作详情标签
            }
        }

        #endregion

        #region 操作详情

        private void ShowActionDetails(RecordedAction action)
        {
            NoSelectionText.Visibility = Visibility.Collapsed;
            ActionDetailsGrid.Visibility = Visibility.Visible;

            ActionTypeText.Text = action.GetDisplayName();
            TimestampText.Text = action.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff");
            UrlText.Text = action.Url;
            PageTitleText.Text = action.PageTitle;
            ValueText.Text = action.Value;

            // 显示元素信息
            ElementInfoPanel.Children.Clear();
            if (action.ElementInfo != null)
            {
                var elementInfo = action.ElementInfo;
                AddElementInfoItem("标签名", elementInfo.TagName);
                AddElementInfoItem("ID", elementInfo.ElementId);
                AddElementInfoItem("Class", elementInfo.ClassName);
                AddElementInfoItem("文本内容", elementInfo.TextContent);
                AddElementInfoItem("CSS选择器", elementInfo.CssSelector);
                AddElementInfoItem("XPath", elementInfo.XPath);
                AddElementInfoItem("位置", $"({elementInfo.PositionX}, {elementInfo.PositionY})");
            }
            else
            {
                var noElementText = new TextBlock
                {
                    Text = "无元素信息",
                    FontStyle = FontStyles.Italic,
                    Margin = new Thickness(0, 5, 0, 5)
                };
                ElementInfoPanel.Children.Add(noElementText);
            }
        }

        private void AddElementInfoItem(string label, string? value)
        {
            if (string.IsNullOrEmpty(value)) return;

            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 2, 0, 2)
            };

            var labelText = new TextBlock
            {
                Text = $"{label}:",
                FontWeight = FontWeights.Bold,
                Width = 80,
                Margin = new Thickness(0, 0, 10, 0)
            };

            var valueText = new TextBox
            {
                Text = value,
                IsReadOnly = true,
                Background = new SolidColorBrush(Color.FromRgb(248, 249, 250)),
                BorderThickness = new Thickness(0),
                TextWrapping = TextWrapping.Wrap
            };

            panel.Children.Add(labelText);
            panel.Children.Add(valueText);
            ElementInfoPanel.Children.Add(panel);
        }

        private void CopyElementSelector_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedAction?.ElementInfo != null)
            {
                var selector = _selectedAction.ElementInfo.GetBestSelector();
                Clipboard.SetText(selector);
                StatusTextBlock.Text = "元素选择器已复制到剪贴板";
            }
        }

        private void CopyActionInfo_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedAction != null)
            {
                var actionInfo = $"操作类型: {_selectedAction.GetDisplayName()}\n" +
                               $"时间: {_selectedAction.Timestamp:yyyy-MM-dd HH:mm:ss}\n" +
                               $"描述: {_selectedAction.Description}\n" +
                               $"URL: {_selectedAction.Url}\n" +
                               $"页面标题: {_selectedAction.PageTitle}\n" +
                               $"操作值: {_selectedAction.Value}\n" +
                               $"元素选择器: {_selectedAction.GetElementSelector()}";
                
                Clipboard.SetText(actionInfo);
                StatusTextBlock.Text = "操作详细信息已复制到剪贴板";
            }
        }

        #endregion

        #region 网络请求管理

        private async Task LoadSessionNetworkRequestsAsync(Guid sessionId)
        {
            try
            {
                var requests = await _databaseService.GetSessionNetworkRequestsAsync(sessionId);
                _networkRequests.Clear();
                foreach (var request in requests)
                {
                    _networkRequests.Add(request);
                }
                
                StatusTextBlock.Text = $"已加载 {requests.Count} 个网络请求";
            }
            catch (Exception ex)
            {
                StatusTextBlock.Text = $"加载网络请求失败: {ex.Message}";
            }
        }

        private async void FilterNetworkRequests(object sender, EventArgs e)
        {
            if (_selectedSession == null) return;

            try
            {
                string? method = null;
                if (MethodFilterCombo.SelectedIndex > 0)
                {
                    method = MethodFilterCombo.SelectedItem.ToString();
                }

                var urlFilter = NetworkUrlFilterTextBox.Text.Trim();
                if (string.IsNullOrEmpty(urlFilter)) urlFilter = null;

                int? statusCodeRange = null;
                if (StatusCodeFilterCombo.SelectedIndex > 0)
                {
                    var selectedStatus = StatusCodeFilterCombo.SelectedItem.ToString();
                    // 这里可以根据选择的状态码范围进行更精确的筛选
                }

                var requests = await _databaseService.SearchNetworkRequestsAsync(
                    _selectedSession.Id, method, urlFilter, statusCodeRange);
                
                _networkRequests.Clear();
                foreach (var request in requests)
                {
                    _networkRequests.Add(request);
                }
            }
            catch (Exception ex)
            {
                StatusTextBlock.Text = $"筛选网络请求失败: {ex.Message}";
            }
        }

        private void ClearNetworkFilter_Click(object sender, RoutedEventArgs e)
        {
            MethodFilterCombo.SelectedIndex = 0;
            NetworkUrlFilterTextBox.Text = "";
            StatusCodeFilterCombo.SelectedIndex = 0;
        }

        /// <summary>
        /// 复制cURL命令
        /// </summary>
        private void CopyCurl_Click(object sender, RoutedEventArgs e)
        {
            if (NetworkRequestsListView.SelectedItem is NetworkRequest selectedRequest)
            {
                var curlCommand = GenerateCurlCommand(selectedRequest);
                Clipboard.SetText(curlCommand);
                StatusTextBlock.Text = "cURL命令已复制到剪贴板";
            }
            else
            {
                MessageBox.Show("请先选择要复制cURL命令的网络请求", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void CopyNetworkRequest_Click(object sender, RoutedEventArgs e)
        {
            if (NetworkRequestsListView.SelectedItem is NetworkRequest selectedRequest)
            {
                var requestInfo = GenerateCompleteRequestInfo(selectedRequest);
                Clipboard.SetText(requestInfo);
                StatusTextBlock.Text = "完整网络请求信息已复制到剪贴板";
            }
            else
            {
                MessageBox.Show("请先选择要复制的网络请求", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        /// <summary>
        /// 生成完整的网络请求信息
        /// </summary>
        private string GenerateCompleteRequestInfo(NetworkRequest request)
        {
            var info = new System.Text.StringBuilder();
            
            // 基本信息
            info.AppendLine("=== 网络请求完整信息 ===");
            info.AppendLine();
            info.AppendLine("📄 基本信息:");
            info.AppendLine($"  请求方法: {request.Method}");
            info.AppendLine($"  请求URL: {request.Url}");
            info.AppendLine($"  状态码: {request.StatusCode} {request.StatusText}");
            info.AppendLine($"  内容类型: {request.ContentType}");
            info.AppendLine($"  内容长度: {request.ContentLength} bytes");
            info.AppendLine($"  请求耗时: {request.Duration} ms");
            info.AppendLine($"  发起方式: {request.InitiatorType}");
            info.AppendLine($"  时间戳: {request.Timestamp:yyyy-MM-dd HH:mm:ss.fff}");
            info.AppendLine();

            // 请求头
            info.AppendLine("📤 请求头 (Request Headers):");
            info.AppendLine(FormatJsonForCopy(request.RequestHeaders));
            info.AppendLine();

            // 请求体
            if (!string.IsNullOrEmpty(request.RequestBody))
            {
                info.AppendLine("📤 请求体 (Request Body):");
                info.AppendLine(FormatBodyForCopy(request.RequestBody, request.ContentType));
                info.AppendLine();
            }

            // 响应头
            info.AppendLine("📥 响应头 (Response Headers):");
            info.AppendLine(FormatJsonForCopy(request.ResponseHeaders));
            info.AppendLine();

            // 响应体
            if (!string.IsNullOrEmpty(request.ResponseBody))
            {
                info.AppendLine("📥 响应体 (Response Body):");
                var responseBody = request.ResponseBody.Length > 5000 
                    ? request.ResponseBody.Substring(0, 5000) + "\n... (已截断，完整内容请查看响应信息标签)"
                    : request.ResponseBody;
                info.AppendLine(FormatBodyForCopy(responseBody, request.ContentType));
                info.AppendLine();
            }

            // Cookie信息
            info.AppendLine("🍪 Cookie信息:");
            var cookieInfo = GenerateCookieInfo(request);
            if (!string.IsNullOrEmpty(cookieInfo))
            {
                info.AppendLine(cookieInfo);
            }
            else
            {
                info.AppendLine("  无Cookie信息");
            }
            info.AppendLine();

            // cURL命令
            info.AppendLine("⚡ cURL命令:");
            info.AppendLine(GenerateCurlCommand(request));

            return info.ToString();
        }

        /// <summary>
        /// 格式化JSON用于复制
        /// </summary>
        private string FormatJsonForCopy(string jsonString)
        {
            if (string.IsNullOrEmpty(jsonString) || jsonString == "{}")
                return "  无数据";

            try
            {
                var obj = Newtonsoft.Json.JsonConvert.DeserializeObject(jsonString);
                var formatted = Newtonsoft.Json.JsonConvert.SerializeObject(obj, Newtonsoft.Json.Formatting.Indented);
                // 添加缩进
                return "  " + formatted.Replace("\n", "\n  ");
            }
            catch
            {
                return "  " + jsonString.Replace("\n", "\n  ");
            }
        }

        /// <summary>
        /// 格式化请求/响应体用于复制
        /// </summary>
        private string FormatBodyForCopy(string body, string contentType)
        {
            if (string.IsNullOrEmpty(body))
                return "  无数据";

            if (contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase))
            {
                return FormatJsonForCopy(body);
            }
            else if (contentType.Contains("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase))
            {
                var formatted = FormatUrlEncodedString(body);
                return "  " + formatted.Replace("\n", "\n  ");
            }
            else
            {
                return "  " + body.Replace("\n", "\n  ");
            }
        }

        /// <summary>
        /// 生成Cookie信息用于复制
        /// </summary>
        private string GenerateCookieInfo(NetworkRequest request)
        {
            var info = new System.Text.StringBuilder();
            
            // 请求Cookie
            try
            {
                if (!string.IsNullOrEmpty(request.RequestHeaders) && request.RequestHeaders != "{}")
                {
                    var headers = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, string>>(request.RequestHeaders);
                    var cookieHeader = headers?.FirstOrDefault(h => h.Key.Equals("Cookie", StringComparison.OrdinalIgnoreCase) || 
                                                                   h.Key.Equals("cookie", StringComparison.OrdinalIgnoreCase));
                    
                    if (cookieHeader.HasValue && !string.IsNullOrEmpty(cookieHeader.Value.Value))
                    {
                        info.AppendLine("  请求Cookie:");
                        var cookies = CookieInfo.ParseRequestCookies(cookieHeader.Value.Value);
                        foreach (var cookie in cookies)
                        {
                            info.AppendLine($"    {cookie.Name} = {cookie.Value}");
                        }
                        info.AppendLine();
                    }
                }
            }
            catch { }

            // 响应Set-Cookie
            try
            {
                if (!string.IsNullOrEmpty(request.ResponseHeaders) && request.ResponseHeaders != "{}")
                {
                    var headers = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, string>>(request.ResponseHeaders);
                    var setCookieKey = headers?.Keys.FirstOrDefault(k => 
                        k.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase) ||
                        k.Equals("set-cookie", StringComparison.OrdinalIgnoreCase));
                    
                    if (!string.IsNullOrEmpty(setCookieKey) && headers!.ContainsKey(setCookieKey))
                    {
                        info.AppendLine("  响应Set-Cookie:");
                        var cookies = CookieInfo.ParseSetCookies(headers[setCookieKey]);
                        foreach (var cookie in cookies)
                        {
                            info.AppendLine($"    {cookie.Name} = {cookie.Value}");
                            if (!string.IsNullOrEmpty(cookie.Domain))
                                info.AppendLine($"      Domain: {cookie.Domain}");
                            if (!string.IsNullOrEmpty(cookie.Path))
                                info.AppendLine($"      Path: {cookie.Path}");
                            if (!string.IsNullOrEmpty(cookie.Expires))
                                info.AppendLine($"      Expires: {cookie.Expires}");
                            if (cookie.Secure)
                                info.AppendLine("      Secure: true");
                            if (cookie.HttpOnly)
                                info.AppendLine("      HttpOnly: true");
                        }
                    }
                }
            }
            catch { }

            return info.ToString().TrimEnd();
        }

        private async void DeleteNetworkRequest_Click(object sender, RoutedEventArgs e)
        {
            if (NetworkRequestsListView.SelectedItem is NetworkRequest selectedRequest)
            {
                var result = MessageBox.Show(
                    $"确定要删除这个网络请求吗？\n{selectedRequest.Method} {selectedRequest.Url}",
                    "确认删除",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        await _databaseService.DeleteNetworkRequestAsync(selectedRequest.Id);
                        _networkRequests.Remove(selectedRequest);
                        StatusTextBlock.Text = "网络请求已删除";
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"删除网络请求失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            else
            {
                MessageBox.Show("请先选择要删除的网络请求", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void NetworkRequestsListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (NetworkRequestsListView.SelectedItem is NetworkRequest selectedRequest)
            {
                _selectedNetworkRequest = selectedRequest;
                ShowNetworkRequestDetails(selectedRequest);
                StatusTextBlock.Text = $"选中网络请求: {selectedRequest.Method} {selectedRequest.Url}";
            }
            else
            {
                ClearNetworkRequestDetails();
            }
        }

        /// <summary>
        /// 显示网络请求详细信息
        /// </summary>
        private void ShowNetworkRequestDetails(NetworkRequest request)
        {
            // 显示基本信息
            NetworkBasicInfoPanel.Children.Clear();
            NoNetworkSelectionText.Visibility = Visibility.Collapsed;

            AddNetworkInfoItem("请求方法:", request.Method);
            AddNetworkInfoItem("请求URL:", request.Url);
            AddNetworkInfoItem("状态码:", $"{request.StatusCode} {request.StatusText}");
            AddNetworkInfoItem("内容类型:", request.ContentType);
            AddNetworkInfoItem("内容长度:", $"{request.ContentLength} bytes");
            AddNetworkInfoItem("请求耗时:", $"{request.Duration} ms");
            AddNetworkInfoItem("发起方式:", request.InitiatorType);
            AddNetworkInfoItem("时间戳:", request.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff"));

            // 显示请求头
            RequestHeadersTextBox.Text = FormatJsonString(request.RequestHeaders);
            
            // 显示请求体
            RequestBodyTextBox.Text = FormatRequestBody(request.RequestBody, request.ContentType);
            
            // 显示响应头
            ResponseHeadersTextBox.Text = FormatJsonString(request.ResponseHeaders);
            
            // 显示响应体
            ResponseBodyTextBox.Text = FormatResponseBody(request.ResponseBody, request.ContentType);

            // 显示Cookie信息
            ShowCookieInformation(request);
        }

        /// <summary>
        /// 清空网络请求详情显示
        /// </summary>
        private void ClearNetworkRequestDetails()
        {
            NetworkBasicInfoPanel.Children.Clear();
            NoNetworkSelectionText.Visibility = Visibility.Visible;
            RequestHeadersTextBox.Text = "";
            RequestBodyTextBox.Text = "";
            ResponseHeadersTextBox.Text = "";
            ResponseBodyTextBox.Text = "";
            RequestCookiesTextBox.Text = "选择网络请求查看Cookie信息";
            ResponseCookiesTextBox.Text = "选择网络请求查看Cookie信息";
        }

        /// <summary>
        /// 显示Cookie信息
        /// </summary>
        private void ShowCookieInformation(NetworkRequest request)
        {
            // 解析请求Cookie
            var requestCookiesText = new System.Text.StringBuilder();
            try
            {
                if (!string.IsNullOrEmpty(request.RequestHeaders) && request.RequestHeaders != "{}")
                {
                    var headers = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, string>>(request.RequestHeaders);
                    var cookieHeader = headers?.FirstOrDefault(h => h.Key.Equals("Cookie", StringComparison.OrdinalIgnoreCase) || 
                                                                   h.Key.Equals("cookie", StringComparison.OrdinalIgnoreCase));
                    
                    if (cookieHeader.HasValue && !string.IsNullOrEmpty(cookieHeader.Value.Value))
                    {
                        var cookies = CookieInfo.ParseRequestCookies(cookieHeader.Value.Value);
                        foreach (var cookie in cookies)
                        {
                            requestCookiesText.AppendLine($"🍪 {cookie.Name}");
                            requestCookiesText.AppendLine($"   值: {cookie.Value}");
                            if (!string.IsNullOrEmpty(cookie.Domain))
                                requestCookiesText.AppendLine($"   域: {cookie.Domain}");
                            if (!string.IsNullOrEmpty(cookie.Path))
                                requestCookiesText.AppendLine($"   路径: {cookie.Path}");
                            requestCookiesText.AppendLine();
                        }
                    }
                    
                    if (requestCookiesText.Length == 0)
                    {
                        requestCookiesText.AppendLine("此请求未包含Cookie信息");
                    }
                }
                else
                {
                    requestCookiesText.AppendLine("此请求未包含请求头信息");
                }
            }
            catch (Exception ex)
            {
                requestCookiesText.AppendLine($"解析请求Cookie失败: {ex.Message}");
            }

            // 解析响应Set-Cookie
            var responseCookiesText = new System.Text.StringBuilder();
            try
            {
                if (!string.IsNullOrEmpty(request.ResponseHeaders) && request.ResponseHeaders != "{}")
                {
                    var headers = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, string>>(request.ResponseHeaders);
                    if (headers != null)
                    {
                        var setCookieKey = headers.Keys.FirstOrDefault(k => 
                            k.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase) ||
                            k.Equals("set-cookie", StringComparison.OrdinalIgnoreCase));
                        
                        if (!string.IsNullOrEmpty(setCookieKey) && headers.ContainsKey(setCookieKey))
                        {
                            var cookies = CookieInfo.ParseSetCookies(headers[setCookieKey]);
                            foreach (var cookie in cookies)
                            {
                                responseCookiesText.AppendLine($"🍪 {cookie.Name}");
                                responseCookiesText.AppendLine($"   值: {cookie.Value}");
                                if (!string.IsNullOrEmpty(cookie.Domain))
                                    responseCookiesText.AppendLine($"   域: {cookie.Domain}");
                                if (!string.IsNullOrEmpty(cookie.Path))
                                    responseCookiesText.AppendLine($"   路径: {cookie.Path}");
                                if (!string.IsNullOrEmpty(cookie.Expires))
                                    responseCookiesText.AppendLine($"   过期时间: {cookie.Expires}");
                                if (cookie.Secure)
                                    responseCookiesText.AppendLine("   安全: 是");
                                if (cookie.HttpOnly)
                                    responseCookiesText.AppendLine("   HttpOnly: 是");
                                if (!string.IsNullOrEmpty(cookie.SameSite))
                                    responseCookiesText.AppendLine($"   SameSite: {cookie.SameSite}");
                                responseCookiesText.AppendLine();
                            }
                        }
                        
                        if (responseCookiesText.Length == 0)
                        {
                            responseCookiesText.AppendLine("此响应未设置Cookie");
                        }
                    }
                }
                else
                {
                    responseCookiesText.AppendLine("此响应未包含响应头信息");
                }
            }
            catch (Exception ex)
            {
                responseCookiesText.AppendLine($"解析响应Cookie失败: {ex.Message}");
            }

            // 设置文本框内容
            RequestCookiesTextBox.Text = requestCookiesText.ToString().TrimEnd();
            ResponseCookiesTextBox.Text = responseCookiesText.ToString().TrimEnd();
        }

        /// <summary>
        /// 复制请求Cookie
        /// </summary>
        private void CopyRequestCookies_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(RequestCookiesTextBox.Text) && 
                RequestCookiesTextBox.Text != "选择网络请求查看Cookie信息")
            {
                Clipboard.SetText(RequestCookiesTextBox.Text);
                StatusTextBlock.Text = "请求Cookie信息已复制到剪贴板";
            }
            else
            {
                MessageBox.Show("没有请求Cookie信息可复制", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        /// <summary>
        /// 复制响应Cookie
        /// </summary>
        private void CopyResponseCookies_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(ResponseCookiesTextBox.Text) && 
                ResponseCookiesTextBox.Text != "选择网络请求查看Cookie信息")
            {
                Clipboard.SetText(ResponseCookiesTextBox.Text);
                StatusTextBlock.Text = "响应Cookie信息已复制到剪贴板";
            }
            else
            {
                MessageBox.Show("没有响应Cookie信息可复制", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        /// <summary>
        /// 添加网络信息项
        /// </summary>
        private void AddNetworkInfoItem(string label, string value)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
            
            var labelBlock = new TextBlock 
            { 
                Text = label, 
                FontWeight = FontWeights.Bold, 
                Width = 100,
                VerticalAlignment = VerticalAlignment.Top
            };
            
            var valueTextBox = new TextBox 
            { 
                Text = value, 
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(5, 0, 0, 0),
                FontFamily = new FontFamily("Consolas"),
                IsReadOnly = true,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Cursor = Cursors.IBeam,
                MinWidth = 300,
                VerticalAlignment = VerticalAlignment.Top
            };
            
            // 处理焦点时显示边框
            valueTextBox.GotFocus += (s, e) =>
            {
                valueTextBox.BorderThickness = new Thickness(1);
                valueTextBox.BorderBrush = Brushes.LightBlue;
                valueTextBox.Background = Brushes.White;
            };
            
            valueTextBox.LostFocus += (s, e) =>
            {
                valueTextBox.BorderThickness = new Thickness(0);
                valueTextBox.Background = Brushes.Transparent;
            };
            
            // 双击全选
            valueTextBox.MouseDoubleClick += (s, e) =>
            {
                valueTextBox.SelectAll();
            };
            
            panel.Children.Add(labelBlock);
            panel.Children.Add(valueTextBox);
            NetworkBasicInfoPanel.Children.Add(panel);
        }

        /// <summary>
        /// 格式化JSON字符串
        /// </summary>
        private string FormatJsonString(string jsonString)
        {
            if (string.IsNullOrEmpty(jsonString) || jsonString == "{}")
                return "无数据";

            try
            {
                // 尝试解析和格式化JSON
                var obj = Newtonsoft.Json.JsonConvert.DeserializeObject(jsonString);
                return Newtonsoft.Json.JsonConvert.SerializeObject(obj, Newtonsoft.Json.Formatting.Indented);
            }
            catch
            {
                // 如果不是有效JSON，直接返回原始字符串
                return jsonString;
            }
        }

        /// <summary>
        /// 格式化请求体
        /// </summary>
        private string FormatRequestBody(string body, string contentType)
        {
            if (string.IsNullOrEmpty(body))
                return "无请求体数据";

            // 根据内容类型进行格式化
            if (contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase))
            {
                return FormatJsonString(body);
            }
            else if (contentType.Contains("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase))
            {
                return FormatUrlEncodedString(body);
            }
            else if (contentType.Contains("text/", StringComparison.OrdinalIgnoreCase))
            {
                return body;
            }
            else
            {
                // 二进制数据显示长度信息
                return $"二进制数据 ({body.Length} 字符)";
            }
        }

        /// <summary>
        /// 格式化响应体
        /// </summary>
        private string FormatResponseBody(string body, string contentType)
        {
            if (string.IsNullOrEmpty(body))
                return "无响应体数据";

            // 限制显示长度，避免界面卡顿
            if (body.Length > 50000)
            {
                return $"响应数据过大 ({body.Length} 字符)，仅显示前50000字符:\n\n" + 
                       FormatRequestBody(body.Substring(0, 50000), contentType) + 
                       "\n\n... (数据已截断)";
            }

            return FormatRequestBody(body, contentType);
        }

        /// <summary>
        /// 格式化URL编码字符串
        /// </summary>
        private string FormatUrlEncodedString(string urlEncoded)
        {
            if (string.IsNullOrEmpty(urlEncoded))
                return "无数据";

            var pairs = urlEncoded.Split('&');
            var formatted = new System.Text.StringBuilder();
            
            foreach (var pair in pairs)
            {
                var keyValue = pair.Split('=');
                if (keyValue.Length == 2)
                {
                    var key = Uri.UnescapeDataString(keyValue[0]);
                    var value = Uri.UnescapeDataString(keyValue[1]);
                    formatted.AppendLine($"{key} = {value}");
                }
                else
                {
                    formatted.AppendLine(pair);
                }
            }
            
            return formatted.ToString().Trim();
        }

        /// <summary>
        /// 复制所有基本信息
        /// </summary>
        private void CopyAllBasicInfo_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedNetworkRequest == null) return;

            var info = $"网络请求基本信息:\n" +
                      $"请求方法: {_selectedNetworkRequest.Method}\n" +
                      $"请求URL: {_selectedNetworkRequest.Url}\n" +
                      $"状态码: {_selectedNetworkRequest.StatusCode} {_selectedNetworkRequest.StatusText}\n" +
                      $"内容类型: {_selectedNetworkRequest.ContentType}\n" +
                      $"内容长度: {_selectedNetworkRequest.ContentLength} bytes\n" +
                      $"请求耗时: {_selectedNetworkRequest.Duration} ms\n" +
                      $"发起方式: {_selectedNetworkRequest.InitiatorType}\n" +
                      $"时间戳: {_selectedNetworkRequest.Timestamp:yyyy-MM-dd HH:mm:ss.fff}";

            Clipboard.SetText(info);
            StatusTextBlock.Text = "基本信息已复制到剪贴板";
        }

        /// <summary>
        /// 复制请求URL
        /// </summary>
        private void CopyRequestUrl_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedNetworkRequest == null) return;

            Clipboard.SetText(_selectedNetworkRequest.Url);
            StatusTextBlock.Text = "请求URL已复制到剪贴板";
        }

        /// <summary>
        /// 复制cURL命令
        /// </summary>
        private void CopyCurlCommand_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedNetworkRequest == null) return;

            var curlCommand = GenerateCurlCommand(_selectedNetworkRequest);
            Clipboard.SetText(curlCommand);
            StatusTextBlock.Text = "cURL命令已复制到剪贴板";
        }

        /// <summary>
        /// 生成cURL命令
        /// </summary>
        private string GenerateCurlCommand(NetworkRequest request)
        {
            var curl = $"curl -X {request.Method} \\\n";
            curl += $"  '{request.Url}' \\\n";

            // 添加请求头
            try
            {
                if (!string.IsNullOrEmpty(request.RequestHeaders) && request.RequestHeaders != "{}")
                {
                    var headers = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, string>>(request.RequestHeaders);
                    if (headers != null)
                    {
                        foreach (var header in headers)
                        {
                            // 跳过一些自动生成的头
                            if (header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) ||
                                header.Key.Equals("Host", StringComparison.OrdinalIgnoreCase))
                                continue;

                            curl += $"  -H '{header.Key}: {header.Value}' \\\n";
                        }
                    }
                }
            }
            catch
            {
                // 如果解析失败，忽略请求头
            }

            // 添加请求体
            if (!string.IsNullOrEmpty(request.RequestBody) && 
                (request.Method.Equals("POST", StringComparison.OrdinalIgnoreCase) ||
                 request.Method.Equals("PUT", StringComparison.OrdinalIgnoreCase) ||
                 request.Method.Equals("PATCH", StringComparison.OrdinalIgnoreCase)))
            {
                // 转义请求体中的单引号
                var escapedBody = request.RequestBody.Replace("'", "'\"'\"'");
                curl += $"  -d '{escapedBody}' \\\n";
            }

            // 移除最后的 \ 和换行
            curl = curl.TrimEnd('\\', '\n', ' ');

            return curl;
        }

        #endregion

        #region 数据导出

        private async void Export_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedSession == null)
            {
                MessageBox.Show("请先选择要导出的会话", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var saveDialog = new SaveFileDialog
                {
                    Title = "导出会话数据",
                    Filter = "JSON文件 (*.json)|*.json|CSV文件 (*.csv)|*.csv|所有文件 (*.*)|*.*",
                    FileName = $"{_selectedSession.Name}_{DateTime.Now:yyyyMMdd_HHmmss}"
                };

                if (saveDialog.ShowDialog() == true)
                {
                    var extension = Path.GetExtension(saveDialog.FileName).ToLower();
                    if (extension == ".json")
                    {
                        var jsonData = await _databaseService.ExportSessionToJsonAsync(_selectedSession.Id);
                        await File.WriteAllTextAsync(saveDialog.FileName, jsonData);
                    }
                    else if (extension == ".csv")
                    {
                        // TODO: 实现CSV导出
                        MessageBox.Show("CSV导出功能待实现", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }

                    MessageBox.Show($"数据已导出到: {saveDialog.FileName}", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导出失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region 录制事件处理

        private void OnActionRecorded(object? sender, RecordedAction action)
        {
            Dispatcher.Invoke(() =>
            {
                // 如果当前选中的是正在录制的会话，实时更新操作列表
                if (_selectedSession?.Id == action.SessionId)
                {
                    _actions.Add(action);
                }
                
                ActionCountText.Text = (_recordingService.CurrentSession?.ActionCount ?? 0).ToString();
                StatusTextBlock.Text = $"录制操作: {action.Description}";
            });
        }

        private void OnRecordingStarted(object? sender, RecordingSession session)
        {
            Dispatcher.Invoke(() =>
            {
                StartRecordingBtn.IsEnabled = false;
                StopRecordingBtn.IsEnabled = true;
                RecordingIndicator.Fill = Brushes.Red;
                RecordingStatusText.Text = "正在录制";
                StatusTextBlock.Text = $"开始录制会话: {session.Name}";
                ActionCountText.Text = "0";
                
                // 清空当前操作列表
                _actions.Clear();
            });
        }

        private void OnRecordingStopped(object? sender, RecordingSession session)
        {
            Dispatcher.Invoke(() =>
            {
                StartRecordingBtn.IsEnabled = true;
                StopRecordingBtn.IsEnabled = false;
                RecordingIndicator.Fill = Brushes.Gray;
                RecordingStatusText.Text = "未录制";
                StatusTextBlock.Text = $"录制完成，共记录 {session.ActionCount} 个操作";
            });
        }

        #endregion

        #region 窗口拖动支持

        /// <summary>
        /// 工具栏拖动支持
        /// </summary>
        private void Toolbar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 检查是否点击在空白区域（不是按钮或其他控件）
            if (e.OriginalSource is Border || e.OriginalSource is StackPanel)
            {
                try
                {
                    this.DragMove();
                }
                catch (InvalidOperationException)
                {
                    // 在某些情况下 DragMove 可能会抛出异常，我们忽略它
                }
            }
        }

        /// <summary>
        /// 主Grid拖动支持 - 让用户可以在任何空白区域拖动窗口
        /// </summary>
        private void MainGrid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 只在点击空白区域时允许拖动，避免干扰其他控件的交互
            if (e.OriginalSource is Grid)
            {
                try
                {
                    this.DragMove();
                }
                catch (InvalidOperationException)
                {
                    // 在某些情况下 DragMove 可能会抛出异常，我们忽略它
                }
            }
        }

        #endregion

        protected override void OnClosed(EventArgs e)
        {
            webView?.Dispose();
            _databaseService?.Dispose();
            base.OnClosed(e);
        }
    }
}