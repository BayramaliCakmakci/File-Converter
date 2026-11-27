namespace FileConverter.Core.Abstractions
{
    public interface IImageThumbnailService
    {
        byte[] CreatePngThumbnail(string imagePath, int maxDimension = 260);
    }
}
