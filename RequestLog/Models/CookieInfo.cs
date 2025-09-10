namespace RequestLog.Models
{
    /// <summary>
    /// Cookie信息模型
    /// </summary>
    public class CookieInfo
    {
        public string Name { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public string Domain { get; set; } = string.Empty;
        public string Path { get; set; } = "/";
        public string? Expires { get; set; }
        public bool Secure { get; set; }
        public bool HttpOnly { get; set; }
        public string? SameSite { get; set; }

        /// <summary>
        /// 从Cookie字符串解析Cookie信息
        /// </summary>
        public static CookieInfo ParseFromString(string cookieString)
        {
            var cookie = new CookieInfo();
            
            if (string.IsNullOrEmpty(cookieString))
                return cookie;

            var parts = cookieString.Split(';');
            
            // 第一部分是name=value
            if (parts.Length > 0)
            {
                var nameValue = parts[0].Trim().Split('=', 2);
                if (nameValue.Length == 2)
                {
                    cookie.Name = nameValue[0].Trim();
                    cookie.Value = nameValue[1].Trim();
                }
                else if (nameValue.Length == 1)
                {
                    cookie.Name = nameValue[0].Trim();
                    cookie.Value = "";
                }
            }

            // 解析其他属性
            for (int i = 1; i < parts.Length; i++)
            {
                var part = parts[i].Trim();
                var keyValue = part.Split('=', 2);
                var key = keyValue[0].Trim().ToLowerInvariant();
                var value = keyValue.Length > 1 ? keyValue[1].Trim() : "";

                switch (key)
                {
                    case "domain":
                        cookie.Domain = value;
                        break;
                    case "path":
                        cookie.Path = value;
                        break;
                    case "expires":
                        cookie.Expires = value;
                        break;
                    case "secure":
                        cookie.Secure = true;
                        break;
                    case "httponly":
                        cookie.HttpOnly = true;
                        break;
                    case "samesite":
                        cookie.SameSite = value;
                        break;
                }
            }

            return cookie;
        }

        /// <summary>
        /// 从Cookie头字符串解析多个Cookie
        /// </summary>
        public static List<CookieInfo> ParseRequestCookies(string cookieHeader)
        {
            var cookies = new List<CookieInfo>();
            
            if (string.IsNullOrEmpty(cookieHeader))
                return cookies;

            // 请求Cookie格式: name1=value1; name2=value2
            var pairs = cookieHeader.Split(';');
            foreach (var pair in pairs)
            {
                var trimmed = pair.Trim();
                if (string.IsNullOrEmpty(trimmed))
                    continue;

                var nameValue = trimmed.Split('=', 2);
                if (nameValue.Length >= 1)
                {
                    cookies.Add(new CookieInfo
                    {
                        Name = nameValue[0].Trim(),
                        Value = nameValue.Length > 1 ? nameValue[1].Trim() : ""
                    });
                }
            }

            return cookies;
        }

        /// <summary>
        /// 从Set-Cookie头解析Cookie
        /// </summary>
        public static List<CookieInfo> ParseSetCookies(string setCookieHeaders)
        {
            var cookies = new List<CookieInfo>();
            
            if (string.IsNullOrEmpty(setCookieHeaders))
                return cookies;

            // Set-Cookie可能有多个，用换行分隔
            var lines = setCookieHeaders.Split('\n');
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    cookies.Add(ParseFromString(trimmed));
                }
            }

            return cookies;
        }
    }
}

