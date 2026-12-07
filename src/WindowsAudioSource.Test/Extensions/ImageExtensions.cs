using System.Drawing;

namespace WindowsAudioSource.Test.Extensions
{
    public static class ImageExtensions
    {
        /// <summary>
        /// Gets the raw bytes of the given image.
        /// </summary>
        /// <param name="image">Image to get the bytes of.</param>
        /// <param name="imageConverter">Optional image converter to use instead of creating a new instance.</param>
        /// <returns>A byte array representing the image.</returns>
        public static byte[] GetBytes(this Image image, ImageConverter imageConverter = null)
        {
            if (image == null)
            {
                return null;
            }

            imageConverter = imageConverter ?? new ImageConverter();
            using (var imageCopy = new Bitmap(image))
            {
                return imageConverter.ConvertTo(imageCopy, typeof(byte[])) as byte[];
            }
        }
    }
}
