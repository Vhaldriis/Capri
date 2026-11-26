using System;
using System.Reflection;

namespace CapriDesktop
{
    internal sealed class Track
    {
        internal string Title = "";
        internal string Artist = "";
        internal string App = "";
        internal bool Playing;
        internal string Key { get { return Title + "|" + Artist; } }
    }

    internal static class Music
    {
        private static Type managerType;
        private static Type sessionType;
        private static Type infoType;
        private static Type propertiesType;
        private static MethodInfo asTask;
        private static bool? usable;

        private static bool Prepare()
        {
            if (usable != null) return usable.Value;
            try
            {
                Assembly runtime = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
                Type extensions = runtime.GetType("System.WindowsRuntimeSystemExtensions");
                foreach (MethodInfo method in extensions.GetMethods())
                    if (method.Name == "AsTask" && method.IsGenericMethodDefinition && method.GetParameters().Length == 1 && method.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1") asTask = method;
                managerType = Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType=WindowsRuntime");
                sessionType = Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSession, Windows.Media.Control, ContentType=WindowsRuntime");
                infoType = Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackInfo, Windows.Media.Control, ContentType=WindowsRuntime");
                propertiesType = Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties, Windows.Media.Control, ContentType=WindowsRuntime");
                usable = asTask != null && managerType != null && sessionType != null && infoType != null && propertiesType != null;
            }
            catch (Exception) { usable = false; }
            return usable.Value;
        }

        internal static bool Available { get { return Prepare(); } }

        private static object Wait(object operation, Type result)
        {
            System.Threading.Tasks.Task task = (System.Threading.Tasks.Task)asTask.MakeGenericMethod(result).Invoke(null, new object[] { operation });
            if (!task.Wait(4000)) return null;
            return task.GetType().GetProperty("Result").GetValue(task, null);
        }

        private static string Friendly(string app)
        {
            app = app ?? "";
            int bang = app.IndexOf('!');
            if (bang >= 0 && bang < app.Length - 1) app = app.Substring(bang + 1);
            return app == "MSEdge" ? "Edge" : app.Replace(".exe", "");
        }

        internal static Track Read()
        {
            if (!Prepare()) return null;
            try
            {
                object manager = Wait(managerType.GetMethod("RequestAsync").Invoke(null, null), managerType);
                if (manager == null) return null;
                Track chosen = null;
                foreach (object session in (System.Collections.IEnumerable)managerType.GetMethod("GetSessions").Invoke(manager, null))
                {
                    object info = sessionType.GetMethod("GetPlaybackInfo").Invoke(session, null);
                    int status = Convert.ToInt32(infoType.GetProperty("PlaybackStatus").GetValue(info, null));
                    object properties = Wait(sessionType.GetMethod("TryGetMediaPropertiesAsync").Invoke(session, null), propertiesType);
                    if (properties == null) continue;
                    Track track = new Track();
                    track.Title = ((string)propertiesType.GetProperty("Title").GetValue(properties, null) ?? "").Trim();
                    track.Artist = ((string)propertiesType.GetProperty("Artist").GetValue(properties, null) ?? "").Trim();
                    track.App = Friendly((string)sessionType.GetProperty("SourceAppUserModelId").GetValue(session, null));
                    track.Playing = status == 4;
                    if (track.Title.Length == 0) continue;
                    if (chosen == null || (track.Playing && !chosen.Playing)) chosen = track;
                }
                return chosen;
            }
            catch (Exception) { return null; }
        }
    }
}
