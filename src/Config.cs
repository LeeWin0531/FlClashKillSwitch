using System;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace FlClashKillSwitch
{
    [DataContract]
    public class AppConfig
    {
        [DataMember]
        public string FlClashExe { get; set; }

        [DataMember]
        public string FlClashCoreExe { get; set; }

        [DataMember]
        public string FlClashHelperExe { get; set; }

        [DataMember]
        public string TunIPv4 { get; set; }

        [DataMember]
        public string TunIPv6 { get; set; }

        [DataMember]
        public int PollIntervalMs { get; set; }

        [DataMember]
        public bool AutoSweepEnabled { get; set; }

        [DataMember]
        public int AutoSweepIntervalSeconds { get; set; }

        public AppConfig()
        {
            FlClashExe = "";
            FlClashCoreExe = "";
            FlClashHelperExe = "";
            TunIPv4 = "198.18.0.1";
            TunIPv6 = "";
            PollIntervalMs = 3000;
            AutoSweepEnabled = true;
            AutoSweepIntervalSeconds = 30;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            AutoSweepEnabled = true;
            AutoSweepIntervalSeconds = 30;
        }

        public static string ConfigPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json"); }
        }

        public static AppConfig LoadOrCreate()
        {
            if (File.Exists(ConfigPath))
            {
                try
                {
                    using (var fs = File.OpenRead(ConfigPath))
                    {
                        var ser = new DataContractJsonSerializer(typeof(AppConfig));
                        var cfg = ser.ReadObject(fs) as AppConfig;
                        if (cfg != null)
                        {
                            if (cfg.PollIntervalMs < 1000) cfg.PollIntervalMs = 3000;
                            if (cfg.AutoSweepIntervalSeconds < 10) cfg.AutoSweepIntervalSeconds = 30;
                            if (cfg.FlClashExe == null) cfg.FlClashExe = "";
                            if (cfg.FlClashCoreExe == null) cfg.FlClashCoreExe = "";
                            if (cfg.FlClashHelperExe == null) cfg.FlClashHelperExe = "";
                            if (cfg.TunIPv4 == null) cfg.TunIPv4 = "";
                            if (cfg.TunIPv6 == null) cfg.TunIPv6 = "";
                            return cfg;
                        }
                    }
                }
                catch
                {
                    // Fall back to defaults + auto-detect if config is corrupted
                }
            }

            var fresh = new AppConfig();
            fresh.AutoDetect();
            try
            {
                fresh.Save();
            }
            catch
            {
                // Non-fatal in read-only or non-elevated directories
            }
            return fresh;
        }

        public void Save()
        {
            string tmp = ConfigPath + ".tmp";
            using (var ms = new MemoryStream())
            {
                using (var writer = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, true, true, "  "))
                {
                    var ser = new DataContractJsonSerializer(typeof(AppConfig));
                    ser.WriteObject(writer, this);
                    writer.Flush();
                }
                File.WriteAllBytes(tmp, ms.ToArray());
            }
            File.Copy(tmp, ConfigPath, true);
            File.Delete(tmp);
        }

        public void AutoDetect()
        {
            string detectedDir = null;

            foreach (var procName in new[] { "FlClash", "FlClashCore", "FlClashHelperService" })
            {
                try
                {
                    var procs = Process.GetProcessesByName(procName);
                    foreach (var p in procs)
                    {
                        try
                        {
                            string path = p.MainModule != null ? p.MainModule.FileName : null;
                            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                            {
                                if (procName == "FlClash") FlClashExe = path;
                                else if (procName == "FlClashCore") FlClashCoreExe = path;
                                else if (procName == "FlClashHelperService") FlClashHelperExe = path;

                                if (string.IsNullOrEmpty(detectedDir))
                                    detectedDir = Path.GetDirectoryName(path);
                            }
                        }
                        catch
                        {
                            // Access denied when non-elevated inspecting elevated FlClashCore/Helper
                        }
                        finally
                        {
                            p.Dispose();
                        }
                    }
                }
                catch
                {
                    // Ignore process enumeration issues
                }
            }

            if (!string.IsNullOrEmpty(detectedDir))
            {
                string candidateUi = Path.Combine(detectedDir, "FlClash.exe");
                string candidateCore = Path.Combine(detectedDir, "FlClashCore.exe");
                string candidateHelper = Path.Combine(detectedDir, "FlClashHelperService.exe");
                if (File.Exists(candidateUi)) FlClashExe = candidateUi;
                if (File.Exists(candidateCore)) FlClashCoreExe = candidateCore;
                if (File.Exists(candidateHelper)) FlClashHelperExe = candidateHelper;
            }

            try
            {
                var regex = new Regex("FlClash|Mihomo|Clash|wintun", RegexOptions.IgnoreCase);
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up)
                        continue;

                    if (regex.IsMatch(ni.Name) || regex.IsMatch(ni.Description))
                    {
                        var props = ni.GetIPProperties();
                        foreach (var ua in props.UnicastAddresses)
                        {
                            if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                            {
                                TunIPv4 = ua.Address.ToString();
                            }
                            else if (ua.Address.AddressFamily == AddressFamily.InterNetworkV6 && !ua.Address.IsIPv6LinkLocal)
                            {
                                TunIPv6 = ua.Address.ToString();
                            }
                        }
                    }
                }
            }
            catch
            {
                // Keep existing TUN IP settings on failure
            }
        }
    }
}
