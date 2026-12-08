using System;
using System.IO;
using System.Reflection;

namespace ManjarXBridge.GameLauncher
{
    /// <summary>
    /// Extracts the game's own icon from its executable and stores a PNG copy in the
    /// launcher data folder. Purely local; the executable is only read, never modified.
    /// </summary>
    public static class IconExtractor
    {
        public static string ExtractToPng(string exePath, string iconsDirectory, Guid gameId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                {
                    return null;
                }
                Directory.CreateDirectory(iconsDirectory);
                var target = Path.Combine(iconsDirectory, gameId + ".png");

                var method = typeof(System.Drawing.Icon).GetMethod(
                    "ExtractAssociatedIcon", new[] { typeof(string) });
                if (method == null)
                {
                    return null;
                }

                using (var icon = (System.Drawing.Icon)method.Invoke(null, new object[] { exePath }))
                {
                    if (icon == null)
                    {
                        return null;
                    }
                    using (var bitmap = icon.ToBitmap())
                    {
                        bitmap.Save(target, System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                return target;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Copies a user-selected image into the icons folder as the game icon.</summary>
        public static string CopyImage(string sourceImage, string iconsDirectory, Guid gameId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(sourceImage) || !File.Exists(sourceImage))
                {
                    return null;
                }
                Directory.CreateDirectory(iconsDirectory);
                var ext = Path.GetExtension(sourceImage) ?? ".png";
                if (ext.Length > 5)
                {
                    ext = ".png";
                }
                var target = Path.Combine(iconsDirectory, gameId + "-custom" + ext);
                File.Copy(sourceImage, target, true);
                return target;
            }
            catch
            {
                return null;
            }
        }
    }
}
