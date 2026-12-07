using System.IO;
using System.Reflection;
using UnityEngine;

namespace ShardOfCorruption
{
    /// <summary>
    /// Loads images embedded in the DLL (files in src/Assets are compiled in as resources),
    /// so the mod ships as a single DLL with no extra asset files.
    /// </summary>
    internal static class Assets
    {
        private const string ResourcePrefix = "ShardOfCorruption.Assets.";

        public static Sprite LoadSprite(string fileName)
        {
            var assembly = Assembly.GetExecutingAssembly();
            using (Stream stream = assembly.GetManifestResourceStream(ResourcePrefix + fileName))
            {
                if (stream == null)
                {
                    Log.Error($"Embedded asset not found: {fileName}");
                    return null;
                }

                var bytes = new byte[stream.Length];
                int read = 0;
                while (read < bytes.Length)
                    read += stream.Read(bytes, read, bytes.Length - read);

                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = fileName };
                texture.LoadImage(bytes);
                texture.wrapMode = TextureWrapMode.Clamp;

                var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                sprite.name = Path.GetFileNameWithoutExtension(fileName);
                return sprite;
            }
        }
    }
}
