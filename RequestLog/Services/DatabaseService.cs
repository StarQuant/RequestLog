using Microsoft.EntityFrameworkCore;
using RequestLog.Data;
using RequestLog.Models;

namespace RequestLog.Services
{
    /// <summary>
    /// 数据库服务
    /// </summary>
    public class DatabaseService
    {
        private readonly RecordingDbContext _context;

        public DatabaseService()
        {
            _context = new RecordingDbContext();
        }

        /// <summary>
        /// 初始化数据库
        /// </summary>
        public async Task InitializeAsync()
        {
            await _context.EnsureDatabaseCreatedAsync();
        }

        #region 会话管理

        /// <summary>
        /// 创建新会话
        /// </summary>
        public async Task<RecordingSession> CreateSessionAsync(string name, string description, string baseUrl)
        {
            var session = new RecordingSession
            {
                Name = name,
                Description = description,
                BaseUrl = baseUrl,
                StartTime = DateTime.Now,
                Status = SessionStatus.Recording
            };

            _context.RecordingSessions.Add(session);
            await _context.SaveChangesAsync();
            return session;
        }

        /// <summary>
        /// 获取所有会话
        /// </summary>
        public async Task<List<RecordingSession>> GetSessionsAsync()
        {
            var sessions = await _context.RecordingSessions
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();

            // 为每个会话计算网络请求数量
            foreach (var session in sessions)
            {
                session.NetworkRequestCount = await _context.NetworkRequests
                    .CountAsync(n => n.SessionId == session.Id);
            }

            return sessions;
        }

        /// <summary>
        /// 获取单个会话
        /// </summary>
        public async Task<RecordingSession?> GetSessionAsync(Guid sessionId)
        {
            return await _context.RecordingSessions
                .Include(s => s.Actions)
                .ThenInclude(a => a.ElementInfo)
                .FirstOrDefaultAsync(s => s.Id == sessionId);
        }

        /// <summary>
        /// 更新会话
        /// </summary>
        public async Task UpdateSessionAsync(RecordingSession session)
        {
            session.UpdatedAt = DateTime.Now;
            _context.RecordingSessions.Update(session);
            await _context.SaveChangesAsync();
        }

        /// <summary>
        /// 删除会话
        /// </summary>
        public async Task DeleteSessionAsync(Guid sessionId)
        {
            var session = await _context.RecordingSessions.FindAsync(sessionId);
            if (session != null)
            {
                _context.RecordingSessions.Remove(session);
                await _context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// 完成会话录制
        /// </summary>
        public async Task CompleteSessionAsync(Guid sessionId)
        {
            var session = await _context.RecordingSessions.FindAsync(sessionId);
            if (session != null)
            {
                session.Status = SessionStatus.Completed;
                session.EndTime = DateTime.Now;
                session.ActionCount = await _context.RecordedActions.CountAsync(a => a.SessionId == sessionId);
                await UpdateSessionAsync(session);
            }
        }

        #endregion

        #region 元素信息管理

        /// <summary>
        /// 查找或创建元素信息
        /// </summary>
        public async Task<ElementInfo> FindOrCreateElementInfoAsync(ElementInfo elementInfo)
        {
            elementInfo.GenerateHash();
            
            // 尝试查找已存在的相同元素
            var existing = await _context.ElementInfos
                .FirstOrDefaultAsync(e => e.Hash == elementInfo.Hash);
            
            if (existing != null)
            {
                return existing;
            }

            // 创建新的元素信息
            _context.ElementInfos.Add(elementInfo);
            await _context.SaveChangesAsync();
            return elementInfo;
        }

        /// <summary>
        /// 获取元素信息
        /// </summary>
        public async Task<ElementInfo?> GetElementInfoAsync(Guid elementInfoId)
        {
            return await _context.ElementInfos.FindAsync(elementInfoId);
        }

        #endregion

        #region 操作管理

        /// <summary>
        /// 添加录制操作
        /// </summary>
        public async Task<RecordedAction> AddActionAsync(RecordedAction action)
        {
            // 获取下一个序号
            var lastOrder = await _context.RecordedActions
                .Where(a => a.SessionId == action.SessionId)
                .MaxAsync(a => (int?)a.SequenceOrder) ?? 0;
            
            action.SequenceOrder = lastOrder + 1;

            _context.RecordedActions.Add(action);
            await _context.SaveChangesAsync();
            return action;
        }

        /// <summary>
        /// 获取会话的所有操作
        /// </summary>
        public async Task<List<RecordedAction>> GetSessionActionsAsync(Guid sessionId)
        {
            return await _context.RecordedActions
                .Include(a => a.ElementInfo)
                .Where(a => a.SessionId == sessionId)
                .OrderBy(a => a.SequenceOrder)
                .ToListAsync();
        }

        /// <summary>
        /// 删除操作
        /// </summary>
        public async Task DeleteActionAsync(Guid actionId)
        {
            var action = await _context.RecordedActions.FindAsync(actionId);
            if (action != null)
            {
                _context.RecordedActions.Remove(action);
                await _context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// 批量删除操作
        /// </summary>
        public async Task DeleteActionsAsync(List<Guid> actionIds)
        {
            var actions = await _context.RecordedActions
                .Where(a => actionIds.Contains(a.Id))
                .ToListAsync();
            
            _context.RecordedActions.RemoveRange(actions);
            await _context.SaveChangesAsync();
        }

        /// <summary>
        /// 搜索操作
        /// </summary>
        public async Task<List<RecordedAction>> SearchActionsAsync(Guid sessionId, 
            ActionType? actionType = null, 
            string? urlFilter = null,
            DateTime? startTime = null,
            DateTime? endTime = null)
        {
            var query = _context.RecordedActions
                .Include(a => a.ElementInfo)
                .Where(a => a.SessionId == sessionId);

            if (actionType.HasValue)
                query = query.Where(a => a.ActionType == actionType.Value);

            if (!string.IsNullOrEmpty(urlFilter))
                query = query.Where(a => a.Url.Contains(urlFilter));

            if (startTime.HasValue)
                query = query.Where(a => a.Timestamp >= startTime.Value);

            if (endTime.HasValue)
                query = query.Where(a => a.Timestamp <= endTime.Value);

            return await query.OrderBy(a => a.SequenceOrder).ToListAsync();
        }

        #endregion

        #region 网络请求管理

        /// <summary>
        /// 添加网络请求记录
        /// </summary>
        public async Task<NetworkRequest> AddNetworkRequestAsync(NetworkRequest networkRequest)
        {
            _context.NetworkRequests.Add(networkRequest);
            await _context.SaveChangesAsync();
            return networkRequest;
        }

        /// <summary>
        /// 获取会话的所有网络请求
        /// </summary>
        public async Task<List<NetworkRequest>> GetSessionNetworkRequestsAsync(Guid sessionId)
        {
            return await _context.NetworkRequests
                .Where(nr => nr.SessionId == sessionId)
                .OrderBy(nr => nr.Timestamp)
                .ToListAsync();
        }

        /// <summary>
        /// 搜索网络请求
        /// </summary>
        public async Task<List<NetworkRequest>> SearchNetworkRequestsAsync(Guid sessionId,
            string? method = null,
            string? urlFilter = null,
            int? statusCode = null,
            DateTime? startTime = null,
            DateTime? endTime = null)
        {
            var query = _context.NetworkRequests.Where(nr => nr.SessionId == sessionId);

            if (!string.IsNullOrEmpty(method))
                query = query.Where(nr => nr.Method == method);

            if (!string.IsNullOrEmpty(urlFilter))
                query = query.Where(nr => nr.Url.Contains(urlFilter));

            if (statusCode.HasValue)
                query = query.Where(nr => nr.StatusCode == statusCode.Value);

            if (startTime.HasValue)
                query = query.Where(nr => nr.Timestamp >= startTime.Value);

            if (endTime.HasValue)
                query = query.Where(nr => nr.Timestamp <= endTime.Value);

            return await query.OrderBy(nr => nr.Timestamp).ToListAsync();
        }

        /// <summary>
        /// 删除网络请求
        /// </summary>
        public async Task DeleteNetworkRequestAsync(Guid requestId)
        {
            var request = await _context.NetworkRequests.FindAsync(requestId);
            if (request != null)
            {
                _context.NetworkRequests.Remove(request);
                await _context.SaveChangesAsync();
            }
        }

        #endregion

        #region 数据导出

        /// <summary>
        /// 导出会话数据为JSON（包含操作记录和网络请求）
        /// </summary>
        public async Task<string> ExportSessionToJsonAsync(Guid sessionId)
        {
            var session = await GetSessionAsync(sessionId);
            if (session == null) return string.Empty;

            // 获取该会话的网络请求
            var networkRequests = await _context.NetworkRequests
                .Where(n => n.SessionId == sessionId)
                .OrderBy(n => n.Timestamp)
                .ToListAsync();

            var exportData = new
            {
                Session = new
                {
                    session.Id,
                    session.Name,
                    session.Description,
                    session.StartTime,
                    session.EndTime,
                    session.BaseUrl,
                    Status = session.Status.ToString(),
                    session.ActionCount,
                    NetworkRequestCount = networkRequests.Count
                },
                Actions = session.Actions.Select(a => new
                {
                    a.Id,
                    a.Timestamp,
                    ActionType = a.ActionType.ToString(),
                    a.Url,
                    a.PageTitle,
                    a.Value,
                    a.Description,
                    a.SequenceOrder,
                    ElementInfo = a.ElementInfo == null ? null : new
                    {
                        a.ElementInfo.TagName,
                        a.ElementInfo.ElementId,
                        a.ElementInfo.ClassName,
                        a.ElementInfo.TextContent,
                        a.ElementInfo.CssSelector,
                        a.ElementInfo.XPath,
                        a.ElementInfo.PositionX,
                        a.ElementInfo.PositionY
                    }
                }).ToList(),
                NetworkRequests = networkRequests.Select(n => new
                {
                    n.Id,
                    n.Timestamp,
                    n.Method,
                    n.Url,
                    n.StatusCode,
                    n.StatusText,
                    n.RequestHeaders,
                    n.ResponseHeaders,
                    n.RequestBody,
                    n.ResponseBody,
                    n.ContentType,
                    n.ContentLength,
                    n.Duration,
                    n.InitiatorType
                }).ToList()
            };

            return Newtonsoft.Json.JsonConvert.SerializeObject(exportData, Newtonsoft.Json.Formatting.Indented);
        }

        #endregion

        public void Dispose()
        {
            _context?.Dispose();
        }
    }
}
