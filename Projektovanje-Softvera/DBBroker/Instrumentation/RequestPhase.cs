namespace DatabaseBroker.Instrumentation
{
    public enum RequestPhase
    {
        Deserialization,
        SystemOperation,
        ConnectionOpen,
        Database,
        Commit,
        Serialization,
        Sending
    }
}
