using RequestLog.Models;
using System.Globalization;
using System.Windows.Data;

namespace RequestLog
{
    /// <summary>
    /// 会话状态转换器
    /// </summary>
    public class SessionStatusConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is SessionStatus status)
            {
                return status switch
                {
                    SessionStatus.Recording => "录制中",
                    SessionStatus.Completed => "已完成",
                    SessionStatus.Paused => "已暂停",
                    _ => "未知"
                };
            }
            return "未知";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
