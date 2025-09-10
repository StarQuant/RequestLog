using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RequestLog.Models
{
    /// <summary>
    /// 网络请求记录
    /// </summary>
    public class NetworkRequest
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public Guid SessionId { get; set; }

        [Required]
        public DateTime Timestamp { get; set; } = DateTime.Now;

        [Required]
        [StringLength(10)]
        public string Method { get; set; } = string.Empty; // GET, POST, PUT, DELETE, etc.

        [Required]
        [StringLength(2000)]
        public string Url { get; set; } = string.Empty;

        public int StatusCode { get; set; }

        [StringLength(100)]
        public string StatusText { get; set; } = string.Empty;

        public string RequestHeaders { get; set; } = string.Empty; // JSON格式

        public string ResponseHeaders { get; set; } = string.Empty; // JSON格式

        public string RequestBody { get; set; } = string.Empty;

        public string ResponseBody { get; set; } = string.Empty;

        [StringLength(100)]
        public string ContentType { get; set; } = string.Empty;

        public long ContentLength { get; set; }

        public int Duration { get; set; } // 请求耗时（毫秒）

        [StringLength(50)]
        public string InitiatorType { get; set; } = string.Empty; // script, xhr, fetch, etc.

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // 导航属性
        [ForeignKey("SessionId")]
        public virtual RecordingSession Session { get; set; } = null!;

        /// <summary>
        /// 获取请求的简短描述
        /// </summary>
        public string GetDescription()
        {
            var uri = new Uri(Url);
            var path = uri.PathAndQuery.Length > 50 ? 
                uri.PathAndQuery.Substring(0, 47) + "..." : 
                uri.PathAndQuery;
            return $"{Method} {path} ({StatusCode})";
        }

        /// <summary>
        /// 获取状态颜色（用于UI显示）
        /// </summary>
        public string GetStatusColor()
        {
            return StatusCode switch
            {
                >= 200 and < 300 => "#28A745", // 绿色 - 成功
                >= 300 and < 400 => "#FFC107", // 黄色 - 重定向
                >= 400 and < 500 => "#DC3545", // 红色 - 客户端错误
                >= 500 => "#6F42C1",           // 紫色 - 服务器错误
                _ => "#6C757D"                 // 灰色 - 其他
            };
        }
    }
}
