using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RequestLog.Models
{
    /// <summary>
    /// 录制会话
    /// </summary>
    public class RecordingSession
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        [StringLength(200)]
        public string Name { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        [Required]
        public DateTime StartTime { get; set; } = DateTime.Now;

        public DateTime? EndTime { get; set; }

        [Required]
        [StringLength(500)]
        public string BaseUrl { get; set; } = string.Empty;

        public SessionStatus Status { get; set; } = SessionStatus.Recording;

        public int ActionCount { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        // 网络请求数量（计算属性，不存储在数据库中）
        [NotMapped]
        public int NetworkRequestCount { get; set; } = 0;

        // 导航属性
        public virtual ICollection<RecordedAction> Actions { get; set; } = new List<RecordedAction>();
    }

    /// <summary>
    /// 会话状态枚举
    /// </summary>
    public enum SessionStatus
    {
        Recording = 0,      // 录制中
        Completed = 1,      // 已完成
        Paused = 2         // 已暂停
    }
}
