namespace ART.BE.BL.SystemContext.Utils
{
    public static class TrafficConfigKeys
    {
        public const string GROUP = "Lưu lượng truy cập";
        public const string TRACKING_ENABLED = nameof(TRACKING_ENABLED);
        public const string RATE_LIMIT_PER_MIN = nameof(RATE_LIMIT_PER_MIN);
        public const string AUTO_BLOCK_MINUTES = nameof(AUTO_BLOCK_MINUTES);
        public const string IP_WHITELIST = nameof(IP_WHITELIST);
    }
}
