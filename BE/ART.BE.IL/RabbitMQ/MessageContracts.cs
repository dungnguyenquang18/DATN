namespace ART.BE.IL.RabbitMQ
{
    public static class MqNames
    {
        public const string ExecuteQueue = "job.execute";
        public const string ControlExchange = "job.control";   // fanout
    }

    public record StartJobMessage(long RunId);
    public record CancelJobMessage(long RunId);
}
