using System.ComponentModel.DataAnnotations;

namespace RequestLog.Models
{
    /// <summary>
    /// 页面元素信息
    /// </summary>
    public class ElementInfo
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        [StringLength(50)]
        public string TagName { get; set; } = string.Empty;

        [StringLength(200)]
        public string ElementId { get; set; } = string.Empty;

        [StringLength(500)]
        public string ClassName { get; set; } = string.Empty;

        public string TextContent { get; set; } = string.Empty;

        public string CssSelector { get; set; } = string.Empty;

        public string XPath { get; set; } = string.Empty;

        public string AttributesJson { get; set; } = string.Empty;

        public int? PositionX { get; set; }

        public int? PositionY { get; set; }

        [StringLength(64)]
        public string Hash { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // 导航属性
        public virtual ICollection<RecordedAction> Actions { get; set; } = new List<RecordedAction>();

        /// <summary>
        /// 获取最佳选择器
        /// </summary>
        public string GetBestSelector()
        {
            if (!string.IsNullOrEmpty(ElementId))
                return $"#{ElementId}";
            
            if (!string.IsNullOrEmpty(CssSelector))
                return CssSelector;
                
            if (!string.IsNullOrEmpty(ClassName))
            {
                var firstClass = ClassName.Split(' ')[0];
                return $"{TagName}.{firstClass}";
            }
            
            return XPath;
        }

        /// <summary>
        /// 生成元素哈希（用于去重）
        /// </summary>
        public void GenerateHash()
        {
            var content = $"{TagName}|{ElementId}|{ClassName}|{CssSelector}|{XPath}";
            Hash = content.GetHashCode().ToString("X");
        }
    }
}
