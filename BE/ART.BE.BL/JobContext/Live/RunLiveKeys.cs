namespace ART.BE.BL.JobContext.Live
{
    public static class RunLiveKeys
    {
        public const int TtlSeconds = 15;
        public const int HeartbeatSeconds = 5;
        public const string LiveChannel = "job:live";
        public const string StatusChannel = "job:status";
        public static string Key(Guid runId) => $"run:{runId}:live";
    }
}
