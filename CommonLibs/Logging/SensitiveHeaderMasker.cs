namespace CommonLibs.Logging
{
    public static class SensitiveHeaderMasker
    {
        private static readonly string[] SensitiveHeaders =
        {
            "Authorization",
            "Cookie",
            "Set-Cookie",
            "Password",
            "RefreshToken",
            "AccessToken"
        };

        public static string Mask(string key, string value)
        {
            if (SensitiveHeaders.Any(x => key.Contains(x, StringComparison.OrdinalIgnoreCase)))
            {
                return "***MASKED***";
            }

            return value;
        }
    }
}
