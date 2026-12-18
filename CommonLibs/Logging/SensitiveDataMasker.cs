using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CommonLibs.Logging
{
    // Dùng chung cho mọi nơi log HTTP body/query (SerilogExtension, Log4netExtension, GlobalExceptionMiddleware)
    // và SQL parameters (SqlLoggingHelper) để đảm bảo dữ liệu nhạy cảm luôn được mask nhất quán trước khi ghi log.
    public static class SensitiveDataMasker
    {
        public const string MaskedValue = "***";
        public const string BodyNotLogged = "[body not logged]";

        internal static readonly string[] SensitiveNames =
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

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static bool IsSensitiveName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            return SensitiveNames.Any(sensitive =>
                name.Contains(sensitive, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsBodyLoggingDisabled(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var normalizedPath = path.TrimEnd('/');
            return DisabledBodyPaths.Any(disabledPath =>
                normalizedPath.EndsWith(disabledPath, StringComparison.OrdinalIgnoreCase));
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

            if (contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase) ||
                contentType.Contains("application/problem+json", StringComparison.OrdinalIgnoreCase))
            {
                return MaskJson(body);
            }

            if (contentType.Contains("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase))
            {
                return MaskKeyValuePairs(body);
            }

            return BodyNotLogged;
        }

        public static string MaskQueryString(string? query)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return string.Empty;
            }

            var trimmed = query.StartsWith('?') ? query[1..] : query;
            if (string.IsNullOrEmpty(trimmed))
            {
                return string.Empty;
            }

            return MaskKeyValuePairs(trimmed);
        }

        private static string MaskJson(string json)
        {
            try
            {
                var node = JsonNode.Parse(json);
                if (node == null)
                {
                    return "null";
                }

                MaskJsonNode(node);
                return node.ToJsonString(SerializerOptions);
            }
            catch (Exception)
            {
                return BodyNotLogged;
            }
        }

        private static void MaskJsonNode(JsonNode? node)
        {
            if (node is JsonObject jsonObject)
            {
                foreach (var key in jsonObject.Select(kv => kv.Key).ToList())
                {
                    if (IsSensitiveName(key))
                    {
                        jsonObject[key] = MaskedValue;
                    }
                    else
                    {
                        MaskJsonNode(jsonObject[key]);
                    }
                }
            }
            else if (node is JsonArray jsonArray)
            {
                foreach (var item in jsonArray)
                {
                    MaskJsonNode(item);
                }
            }
        }

        private static string MaskKeyValuePairs(string input)
        {
            var parts = input.Split('&');
            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (string.IsNullOrEmpty(part))
                {
                    continue;
                }

                var separatorIndex = part.IndexOf('=');
                if (separatorIndex < 0)
                {
                    continue;
                }

                var rawKey = part[..separatorIndex];
                var decodedKey = Uri.UnescapeDataString(rawKey.Replace('+', ' '));
                if (IsSensitiveName(decodedKey))
                {
                    parts[i] = $"{rawKey}={MaskedValue}";
                }
            }

            return string.Join('&', parts);
        }
    }
}
