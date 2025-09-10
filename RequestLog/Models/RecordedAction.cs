using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RequestLog.Models
{
    /// <summary>
    /// 录制的用户操作
    /// </summary>
    public class RecordedAction
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public Guid SessionId { get; set; }

        [Required]
        public DateTime Timestamp { get; set; } = DateTime.Now;

        [Required]
        public ActionType ActionType { get; set; }

        [Required]
        [StringLength(1000)]
        public string Url { get; set; } = string.Empty;

        [StringLength(200)]
        public string PageTitle { get; set; } = string.Empty;

        public string Value { get; set; } = string.Empty;

        [StringLength(500)]
        public string Description { get; set; } = string.Empty;

        [Required]
        public int SequenceOrder { get; set; }

        public Guid? ElementInfoId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // 导航属性
        [ForeignKey("SessionId")]
        public virtual RecordingSession Session { get; set; } = null!;

        [ForeignKey("ElementInfoId")]
        public virtual ElementInfo? ElementInfo { get; set; }

        /// <summary>
        /// 获取操作的友好显示名称
        /// </summary>
        public string GetDisplayName()
        {
            return ActionType switch
            {
                ActionType.Click => "点击",
                ActionType.Input => "输入",
                ActionType.Select => "选择",
                ActionType.NavigateTo => "导航",
                ActionType.Scroll => "滚动",
                ActionType.KeyPress => "按键",
                ActionType.Hover => "悬停",
                ActionType.DoubleClick => "双击",
                ActionType.RightClick => "右击",
                ActionType.Wait => "等待",
                _ => ActionType.ToString()
            };
        }

        /// <summary>
        /// 获取元素选择器
        /// </summary>
        public string GetElementSelector()
        {
            return ElementInfo?.GetBestSelector() ?? string.Empty;
        }
    }

    /// <summary>
    /// 操作类型枚举
    /// </summary>
    public enum ActionType
    {
        Click = 1,
        Input = 2,
        Select = 3,
        NavigateTo = 4,
        Scroll = 5,
        KeyPress = 6,
        Hover = 7,
        DoubleClick = 8,
        RightClick = 9,
        Wait = 10
    }
}
