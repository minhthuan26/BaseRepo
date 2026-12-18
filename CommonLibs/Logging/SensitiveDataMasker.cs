using Microsoft.AspNetCore.Http;
using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CommonLibs.Logging
{
    // Dùng chung cho mọi nơi log HTTP body/query và tham số SQL (SerilogExtension, Log4netExtension,
    // GlobalExceptionMiddleware, SqlLoggingHelper) để đảm bảo dữ liệu nhạy cảm luôn được che nhất quán.
    public static class SensitiveDataMasker
    {
        public const string MaskedValue = "***";
        public const string BodyNotLogged = "[body not logged]";

        private static readonly string[] SensitiveKeywords =
        {
            "password",
            "token",
            "secret",
            "authorization",
            "apikey",
            "connectionstring",
            "otp"
        };

        private static readonly string[] DisabledBodyPaths =
        {
            "/authorization/login",
            "/authorization/renew-token",
            "/change-password",
            "/reset-password",
            "/import-users"
        };

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static bool IsSensitiveKey(string? key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            return SensitiveKeywords.Any(keyword =>
                key.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsBodyLoggingDisabled(PathString path)
        {
            return IsBodyLoggingDisabled(path.Value);
        }

        public static bool IsBodyLoggingDisabled(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var normalized = path.TrimEnd('/');
            return DisabledBodyPaths.Any(disabledPath =>
                normalized.EndsWith(disabledPath, StringComparison.OrdinalIgnoreCase));
        }

        public static string MaskQueryString(string? query)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return string.Empty;
            }

            var hasLeadingQuestionMark = query.StartsWith('?');
            var raw = hasLeadingQuestionMark ? query[1..] : query;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            var masked = MaskFormEncoded(raw);
            return hasLeadingQuestionMark ? "?" + masked : masked;
        }

        public static string MaskBody(string? body, string? contentType)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return string.Empty;
            }

            if (string.IsNullOrWhiteSpace(contentType))
            {
                return BodyNotLogged;
            }

            if (IsJsonContentType(contentType))
            {
                return MaskJsonBody(body);
            }

            if (contentType.Contains("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase))
            {
                return MaskFormEncoded(body);
            }

            return BodyNotLogged;
        }

        public static string TrimBody(string? body, int maxLength = 5000)
        {
            if (string.IsNullOrWhiteSpace(body) || maxLength <= 0)
            {
                return string.Empty;
            }

            return body.Length <= maxLength
                ? body
                : body[..maxLength] + "...(trimmed)";
        }

        public static bool IsJsonOrFormContentType(string? contentType)
        {
            if (string.IsNullOrWhiteSpace(contentType))
            {
                return false;
            }

            return IsJsonContentType(contentType)
                || contentType.Contains("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsJsonContentType(string contentType)
        {
            return contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase)
                || contentType.Contains("application/problem+json", StringComparison.OrdinalIgnoreCase)
                || contentType.Contains("+json", StringComparison.OrdinalIgnoreCase);
        }

        private static string MaskJsonBody(string body)
        {
            try
            {
                var node = JsonNode.Parse(body);
                if (node is null)
                {
                    return body.Trim().Equals("null", StringComparison.OrdinalIgnoreCase)
                        ? "null"
                        : BodyNotLogged;
                }

                MaskJsonNode(node);
                return node.ToJsonString(JsonOptions);
            }
            // Fail-closed: System.Text.Json có thể ném loại ngoại lệ khác (vd: ArgumentException với surrogate lẻ)
            catch (Exception)
            {
                return BodyNotLogged;
            }
        }

        private static void MaskJsonNode(JsonNode node)
        {
            if (node is JsonObject obj)
            {
                foreach (var property in obj.ToList())
                {
                    if (IsSensitiveKey(property.Key))
                    {
                        obj[property.Key] = MaskedValue;
                    }
                    else if (property.Value is not null)
                    {
                        MaskJsonNode(property.Value);
                    }
                }
            }
            else if (node is JsonArray array)
            {
                foreach (var item in array)
                {
                    if (item is not null)
                    {
                        MaskJsonNode(item);
                    }
                }
            }
        }

        private static string MaskFormEncoded(string raw)
        {
            var segments = raw.Split('&');
            for (var i = 0; i < segments.Length; i++)
            {
                var segment = segments[i];
                var eqIndex = segment.IndexOf('=');
                if (eqIndex < 0)
                {
                    continue;
                }

                var rawKey = segment[..eqIndex];
                var decodedKey = WebUtility.UrlDecode(rawKey);
                if (IsSensitiveKey(decodedKey))
                {
                    segments[i] = $"{rawKey}={MaskedValue}";
                }
            }

            return string.Join('&', segments);
        }
    }
}
