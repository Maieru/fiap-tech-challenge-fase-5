namespace FIAP.X.Shared.Messaging;

public static class VideoObjectKeys
{
    public static string OutputPrefix(Guid videoId) => $"outputs/{videoId:D}/";
}