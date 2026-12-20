namespace FIAP.X.VideoService.Application;

public static class VideoUploadLimits
{
    public const long MaxVideoBytes = 100 * 1024 * 1024;
    public const long MaxRequestBytes = MaxVideoBytes + 1024 * 1024;
    public const int MaxOwnerIdLength = 255;
    public const int MaxFileNameLength = 255;
}