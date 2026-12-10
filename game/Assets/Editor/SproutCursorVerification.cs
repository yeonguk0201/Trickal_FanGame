using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    public static class SproutCursorVerification
    {
        [MenuItem("Trickal/Verify/Sprout Cursor")]
        public static void Verify()
        {
            var cursor = Resources.Load<Texture2D>("SproutCursor");
            if (!cursor || !cursor.isReadable || cursor.width != 64 || cursor.height != 64 ||
                cursor.format != TextureFormat.RGBA32 || cursor.mipmapCount != 1 ||
                cursor.GetPixel(0, 0).a > 0.05f || cursor.GetPixel(9, 53).a < 0.5f)
                throw new System.InvalidOperationException($"Invalid cursor import or hotspot: {cursor?.width}, {cursor?.format}");
            foreach (float pressure in new[] { 0.25f, 0.5f, 0.75f, 1f, -0.15f, -0.3f })
            {
                var frame = Frontend.SproutCursor.CreatePose(cursor, pressure);
                try
                {
                    if (frame.GetPixel(9, 53).a < 0.5f || frame.GetPixel(0, 0).a > 0.05f ||
                        frame.GetPixel(26, 37).a < 0.9f ||
                        (LeafHeight(cursor) - LeafHeight(frame)) * Mathf.Sign(pressure) <= 0)
                        throw new System.InvalidOperationException($"Invalid cursor pose at {pressure}");
                }
                finally { Object.DestroyImmediate(frame); }
            }
            Debug.Log("Sprout cursor verified.");
        }

        static float LeafHeight(Texture2D texture)
        {
            float sum = 0, weight = 0;
            for (int x = 44; x < 64; x++)
            for (int y = 0; y < 36; y++)
            {
                float alpha = texture.GetPixel(x, y).a;
                sum += y * alpha;
                weight += alpha;
            }
            if (weight < 10) throw new System.InvalidOperationException("Missing sprout");
            return sum / weight;
        }
    }
}
