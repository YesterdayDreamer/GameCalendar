using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace LittleCountdown
{
    // Settings, event cache and diagnostics always use the same directory.
    public sealed class StorageService
    {
        private static readonly Lazy<string> DefaultDirectory = new Lazy<string>(() =>
            ResolveDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data"),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)));

        internal static string ApplicationDirectory { get { return DefaultDirectory.Value; } }
        public string DataDirectoryPath { get; private set; }

        public StorageService() : this(ApplicationDirectory) { }
        internal StorageService(string path) { DataDirectoryPath = path; }

        internal static string ResolveDirectory(string portable, string localRoot)
        {
            if (CanWrite(portable)) return portable;
            string fallback = Path.Combine(localRoot, "GameCalendar");
            if (!CanWrite(fallback))
                throw new IOException("无法写入游戏日历的数据目录，请检查磁盘空间和目录权限。");

            // Copy an existing portable installation only on first use of this
            // fallback. A previously shared LittleCountdown cache is ambiguous.
            string settings = Path.Combine(fallback, "calendar-settings.json");
            if (!File.Exists(settings))
            {
                MigrateIfPresent(portable, fallback, "calendar-settings.json");
                MigrateIfPresent(portable, fallback, "game-events-cache.json");
            }
            return fallback;
        }

        private static bool CanWrite(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                using (FileStream probe = new FileStream(Path.Combine(path, Path.GetRandomFileName()),
                    FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
                    probe.WriteByte(0);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static void MigrateIfPresent(string from, string to, string name)
        {
            string source = Path.Combine(from, name);
            string target = Path.Combine(to, name);
            if (!File.Exists(source) || File.Exists(target)) return;
            string temporary = target + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.Copy(source, temporary);
                File.Move(temporary, target);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        internal static T ReadSettings<T>(string path) where T : class
        {
            // A missing file means first launch. Locked, unreadable or corrupt
            // settings must stop startup before any automatic save can run.
            try
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    var serializer = new DataContractJsonSerializer(typeof(T));
                    T value = serializer.ReadObject(stream) as T;
                    if (value == null) throw new SerializationException("设置文件内容为空。");
                    return value;
                }
            }
            catch (FileNotFoundException) { return null; }
        }

        internal static void WriteSettings<T>(string path, T settings)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    new DataContractJsonSerializer(typeof(T)).WriteObject(stream, settings);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
