using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace Thoughtss
{
    internal static class GalleryPhoto
    {
        public static void Save(byte[] png, string label, string phrase, float[] sticker,
            Action<string> result)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            const string legacyWrite = "android.permission.WRITE_EXTERNAL_STORAGE";
            using var version = new AndroidJavaClass("android.os.Build$VERSION");
            if (version.GetStatic<int>("SDK_INT") < 29 &&
                !Permission.HasUserAuthorizedPermission(legacyWrite))
            {
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => Write(png, label, phrase, sticker, result);
                callbacks.PermissionDenied += _ => result("Разреши сохранение фото в настройках.");
                Permission.RequestUserPermission(legacyWrite, callbacks);
                return;
            }

            Write(png, label, phrase, sticker, result);
#else
            result("Сохранение в галерею доступно на Android.");
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static void Write(byte[] png, string label, string phrase, float[] sticker,
            Action<string> result)
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var gallery = new AndroidJavaClass("com.thoughtss.gallery.PhotoGallery");
                string filename = $"Thoughtss_{DateTime.Now:yyyyMMdd_HHmmss_fff}.jpg";
                var data = new sbyte[png.Length];
                Buffer.BlockCopy(png, 0, data, 0, png.Length);
                gallery.CallStatic("save", activity, data, filename, label, phrase, sticker);
                result("Снимок сохранён в альбом Thoughtss.");
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Thoughtss gallery: {exception.Message}");
                result("Не удалось сохранить снимок. Попробуй ещё раз.");
            }
        }
#endif
    }
}
