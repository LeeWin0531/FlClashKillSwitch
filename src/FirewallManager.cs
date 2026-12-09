using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace FlClashKillSwitch
{
    [DataContract]
    public class RuleFingerprint
    {
        [DataMember] public string Name { get; set; }
        [DataMember] public string Grouping { get; set; }
        [DataMember] public string ApplicationName { get; set; }
        [DataMember] public string ServiceName { get; set; }
        [DataMember] public int Protocol { get; set; }
        [DataMember] public string LocalPorts { get; set; }
        [DataMember] public string RemotePorts { get; set; }
        [DataMember] public string LocalAddresses { get; set; }
        [DataMember] public string RemoteAddresses { get; set; }
        [DataMember] public int Profiles { get; set; }
        [DataMember] public string InterfaceTypes { get; set; }
        [DataMember] public string Description { get; set; }

        private static string N(string s)
        {
            return s ?? "";
        }

        public static RuleFingerprint FromComRule(dynamic rule)
        {
            return new RuleFingerprint
            {
                Name = N((string)rule.Name),
                Grouping = N((string)rule.Grouping),
                ApplicationName = N((string)rule.ApplicationName),
                ServiceName = N((string)rule.ServiceName),
                Protocol = (int)rule.Protocol,
                LocalPorts = N((string)rule.LocalPorts),
                RemotePorts = N((string)rule.RemotePorts),
                LocalAddresses = N((string)rule.LocalAddresses),
                RemoteAddresses = N((string)rule.RemoteAddresses),
                Profiles = (int)rule.Profiles,
                InterfaceTypes = N((string)rule.InterfaceTypes),
                Description = N((string)rule.Description)
            };
        }

        public bool Matches(dynamic rule)
        {
            return string.Equals(N(Name), N((string)rule.Name), StringComparison.Ordinal)
                && string.Equals(N(Grouping), N((string)rule.Grouping), StringComparison.Ordinal)
                && string.Equals(N(ApplicationName), N((string)rule.ApplicationName), StringComparison.OrdinalIgnoreCase)
                && string.Equals(N(ServiceName), N((string)rule.ServiceName), StringComparison.OrdinalIgnoreCase)
                && Protocol == (int)rule.Protocol
                && string.Equals(N(LocalPorts), N((string)rule.LocalPorts), StringComparison.Ordinal)
                && string.Equals(N(RemotePorts), N((string)rule.RemotePorts), StringComparison.Ordinal)
                && string.Equals(N(LocalAddresses), N((string)rule.LocalAddresses), StringComparison.Ordinal)
                && string.Equals(N(RemoteAddresses), N((string)rule.RemoteAddresses), StringComparison.Ordinal)
                && Profiles == (int)rule.Profiles
                && string.Equals(N(InterfaceTypes), N((string)rule.InterfaceTypes), StringComparison.Ordinal)
                && string.Equals(N(Description), N((string)rule.Description), StringComparison.Ordinal);
        }

        public bool SameIdentity(RuleFingerprint other)
        {
            if (other == null) return false;
            return string.Equals(N(Name), N(other.Name), StringComparison.Ordinal)
                && string.Equals(N(Grouping), N(other.Grouping), StringComparison.Ordinal)
                && string.Equals(N(ApplicationName), N(other.ApplicationName), StringComparison.OrdinalIgnoreCase)
                && string.Equals(N(ServiceName), N(other.ServiceName), StringComparison.OrdinalIgnoreCase)
                && Protocol == other.Protocol
                && string.Equals(N(LocalPorts), N(other.LocalPorts), StringComparison.Ordinal)
                && string.Equals(N(RemotePorts), N(other.RemotePorts), StringComparison.Ordinal)
                && string.Equals(N(LocalAddresses), N(other.LocalAddresses), StringComparison.Ordinal)
                && string.Equals(N(RemoteAddresses), N(other.RemoteAddresses), StringComparison.Ordinal)
                && Profiles == other.Profiles
                && string.Equals(N(InterfaceTypes), N(other.InterfaceTypes), StringComparison.Ordinal)
                && string.Equals(N(Description), N(other.Description), StringComparison.Ordinal);
        }
    }

    public class FirewallStatus
    {
        public bool ProtectionEnabled { get; set; }
        public bool DomainFirewallEnabled { get; set; }
        public bool PrivateFirewallEnabled { get; set; }
        public bool PublicFirewallEnabled { get; set; }
        public int DomainDefaultOutbound { get; set; }
        public int PrivateDefaultOutbound { get; set; }
        public int PublicDefaultOutbound { get; set; }
        public int WhitelistRuleCount { get; set; }
        public int RemainingNonWhitelistOutboundAllowCount { get; set; }
        public List<string> RemainingSampleNames { get; set; }
        public int BackedUpRuleCount { get; set; }

        public FirewallStatus()
        {
            RemainingSampleNames = new List<string>();
        }
    }

    public class OperationSummary
    {
        public int WhitelistCreatedCount { get; set; }
        public int DisabledCount { get; set; }
        public int RestoredCount { get; set; }
        public int FailedCount { get; set; }
        public List<string> SweptRuleNames { get; set; }
        public List<string> Warnings { get; set; }

        public OperationSummary()
        {
            SweptRuleNames = new List<string>();
            Warnings = new List<string>();
        }
    }

    public static class BackupStore
    {
        public static string BackupPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "disabled_rules_backup.json"); }
        }

        public static string FailedBackupPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "disabled_rules_backup.failed.json"); }
        }

        public static List<RuleFingerprint> Load()
        {
            return LoadFromPath(BackupPath);
        }

        public static List<RuleFingerprint> LoadFromPath(string path)
        {
            if (!File.Exists(path))
                return new List<RuleFingerprint>();

            using (var fs = File.OpenRead(path))
            {
                var ser = new DataContractJsonSerializer(typeof(List<RuleFingerprint>));
                var list = ser.ReadObject(fs) as List<RuleFingerprint>;
                return list ?? new List<RuleFingerprint>();
            }
        }

        public static void SaveMerged(List<RuleFingerprint> newlyCaptured)
        {
            var merged = Load();
            if (newlyCaptured != null)
            {
                foreach (var item in newlyCaptured)
                {
                    bool exists = false;
                    foreach (var existing in merged)
                    {
                        if (existing.SameIdentity(item))
                        {
                            exists = true;
                            break;
                        }
                    }
                    if (!exists)
                        merged.Add(item);
                }
            }
            SaveAtomic(BackupPath, merged);
        }

        public static void SaveAtomic(string path, List<RuleFingerprint> items)
        {
            string tmp = path + ".tmp";
            using (var ms = new MemoryStream())
            {
                using (var writer = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, true, true, "  "))
                {
                    var ser = new DataContractJsonSerializer(typeof(List<RuleFingerprint>));
                    ser.WriteObject(writer, items ?? new List<RuleFingerprint>());
                    writer.Flush();
                }
                File.WriteAllBytes(tmp, ms.ToArray());
            }
            File.Copy(tmp, path, true);
            File.Delete(tmp);
        }

        public static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    public static class FirewallManager
    {
        public const int NET_FW_PROFILE2_DOMAIN = 1;
        public const int NET_FW_PROFILE2_PRIVATE = 2;
        public const int NET_FW_PROFILE2_PUBLIC = 4;
        public const int NET_FW_PROFILE2_ALL = 0x7FFFFFFF;

        public const int NET_FW_RULE_DIR_OUT = 2;
        public const int NET_FW_ACTION_BLOCK = 0;
        public const int NET_FW_ACTION_ALLOW = 1;

        public const int NET_FW_IP_PROTOCOL_ANY = 256;
        public const int NET_FW_IP_PROTOCOL_UDP = 17;
        public const int NET_FW_IP_PROTOCOL_ICMPV6 = 58;

        public const string GroupName = "FlClash-KillSwitch";

        private static readonly int[] AllProfiles = new[]
        {
            NET_FW_PROFILE2_DOMAIN,
            NET_FW_PROFILE2_PRIVATE,
            NET_FW_PROFILE2_PUBLIC
        };

        private static object CreatePolicy()
        {
            Type t = Type.GetTypeFromProgID("HNetCfg.FwPolicy2", true);
            return Activator.CreateInstance(t);
        }

        private static object CreateRule()
        {
            Type t = Type.GetTypeFromProgID("HNetCfg.FWRule", true);
            return Activator.CreateInstance(t);
        }

        private static bool GetProfileBool(object policy, string propName, int profile)
        {
            object val = policy.GetType().InvokeMember(propName, BindingFlags.GetProperty, null, policy, new object[] { profile });
            return Convert.ToBoolean(val);
        }

        private static void SetProfileBool(object policy, string propName, int profile, bool value)
        {
            policy.GetType().InvokeMember(propName, BindingFlags.SetProperty, null, policy, new object[] { profile, value });
        }

        private static int GetProfileInt(object policy, string propName, int profile)
        {
            object val = policy.GetType().InvokeMember(propName, BindingFlags.GetProperty, null, policy, new object[] { profile });
            return Convert.ToInt32(val);
        }

        private static void SetProfileInt(object policy, string propName, int profile, int value)
        {
            policy.GetType().InvokeMember(propName, BindingFlags.SetProperty, null, policy, new object[] { profile, value });
        }

        public static FirewallStatus GetStatus()
        {
            dynamic policy = CreatePolicy();
            var status = new FirewallStatus();

            status.DomainFirewallEnabled = GetProfileBool(policy, "FirewallEnabled", NET_FW_PROFILE2_DOMAIN);
            status.PrivateFirewallEnabled = GetProfileBool(policy, "FirewallEnabled", NET_FW_PROFILE2_PRIVATE);
            status.PublicFirewallEnabled = GetProfileBool(policy, "FirewallEnabled", NET_FW_PROFILE2_PUBLIC);

            status.DomainDefaultOutbound = GetProfileInt(policy, "DefaultOutboundAction", NET_FW_PROFILE2_DOMAIN);
            status.PrivateDefaultOutbound = GetProfileInt(policy, "DefaultOutboundAction", NET_FW_PROFILE2_PRIVATE);
            status.PublicDefaultOutbound = GetProfileInt(policy, "DefaultOutboundAction", NET_FW_PROFILE2_PUBLIC);

            status.ProtectionEnabled = status.DomainFirewallEnabled
                && status.PrivateFirewallEnabled
                && status.PublicFirewallEnabled
                && status.DomainDefaultOutbound == NET_FW_ACTION_BLOCK
                && status.PrivateDefaultOutbound == NET_FW_ACTION_BLOCK
                && status.PublicDefaultOutbound == NET_FW_ACTION_BLOCK;

            foreach (dynamic rule in policy.Rules)
            {
                string grp = rule.Grouping as string ?? "";
                if (string.Equals(grp, GroupName, StringComparison.Ordinal))
                {
                    status.WhitelistRuleCount++;
                    continue;
                }

                if ((int)rule.Direction == NET_FW_RULE_DIR_OUT
                    && (int)rule.Action == NET_FW_ACTION_ALLOW
                    && (bool)rule.Enabled)
                {
                    status.RemainingNonWhitelistOutboundAllowCount++;
                    if (status.RemainingSampleNames.Count < 30)
                    {
                        string name = (rule.Name as string ?? "").Replace("\r", "").Replace("\t", " ");
                        string app = rule.ApplicationName as string ?? "";
                        status.RemainingSampleNames.Add(string.IsNullOrEmpty(app) ? name : name + " [" + app + "]");
                    }
                }
            }

            try
            {
                status.BackedUpRuleCount = BackupStore.Load().Count;
            }
            catch
            {
                status.BackedUpRuleCount = 0;
            }

            return status;
        }

        public static int ValidateWhitelistTemplates(AppConfig cfg)
        {
            var rules = BuildWhitelistRules(cfg, null);
            return rules.Count;
        }

        private static List<dynamic> BuildWhitelistRules(AppConfig cfg, List<string> warnings)
        {
            if (cfg == null) throw new ArgumentNullException("cfg");
            if (string.IsNullOrWhiteSpace(cfg.FlClashCoreExe) || !File.Exists(cfg.FlClashCoreExe))
                throw new InvalidOperationException("找不到 FlClashCore.exe：" + (cfg.FlClashCoreExe ?? "(空)") + "\n请先在“状态详情与配置”中检查路径或点击自动检测。");

            IPAddress parsedV4;
            if (string.IsNullOrWhiteSpace(cfg.TunIPv4) || !IPAddress.TryParse(cfg.TunIPv4.Trim(), out parsedV4) || parsedV4.AddressFamily != AddressFamily.InterNetwork)
                throw new InvalidOperationException("TUN IPv4 地址无效：" + (cfg.TunIPv4 ?? "(空)") + "\n请确认 FlClash 已开启 TUN 模式，或在配置中填写正确的 TUN IPv4（如 198.18.0.1）。");

            string tunV6Clean = "";
            if (!string.IsNullOrWhiteSpace(cfg.TunIPv6))
            {
                IPAddress parsedV6;
                if (!IPAddress.TryParse(cfg.TunIPv6.Trim(), out parsedV6) || parsedV6.AddressFamily != AddressFamily.InterNetworkV6)
                    throw new InvalidOperationException("TUN IPv6 地址无效：" + cfg.TunIPv6);
                if (!IPAddress.IsLoopback(parsedV6))
                    tunV6Clean = parsedV6.ToString();
            }

            var rules = new List<dynamic>();

            rules.Add(BuildProgramAllowRule("KS - Allow FlClashCore", cfg.FlClashCoreExe.Trim()));

            if (!string.IsNullOrWhiteSpace(cfg.FlClashExe))
            {
                if (File.Exists(cfg.FlClashExe.Trim()))
                    rules.Add(BuildProgramAllowRule("KS - Allow FlClash UI", cfg.FlClashExe.Trim()));
                else if (warnings != null)
                    warnings.Add("未找到 FlClash.exe，已跳过 UI 规则: " + cfg.FlClashExe);
            }

            if (!string.IsNullOrWhiteSpace(cfg.FlClashHelperExe))
            {
                if (File.Exists(cfg.FlClashHelperExe.Trim()))
                    rules.Add(BuildProgramAllowRule("KS - Allow FlClashHelperService", cfg.FlClashHelperExe.Trim()));
                else if (warnings != null)
                    warnings.Add("未找到 FlClashHelperService.exe，已跳过 Helper 规则: " + cfg.FlClashHelperExe);
            }

            rules.Add(BuildLocalAddressAllowRule("KS - Allow TUN IPv4", parsedV4.ToString()));

            if (!string.IsNullOrEmpty(tunV6Clean))
                rules.Add(BuildLocalAddressAllowRule("KS - Allow TUN IPv6", tunV6Clean));

            rules.Add(BuildDhcpAllowRule());
            rules.Add(BuildDhcpV6AllowRule());
            rules.Add(BuildIcmpV6NdpAllowRule());
            rules.Add(BuildRemoteAddressAllowRule("KS - Allow Loopback IPv4", "127.0.0.0/8"));
            // Note: Windows Firewall COM rejects "::1" in RemoteAddresses (0xD000000D); WFP inherently allows IPv6 loopback.

            return rules;
        }

        public static OperationSummary EnableProtection(AppConfig cfg)
        {
            var summary = new OperationSummary();
            var whitelistRules = BuildWhitelistRules(cfg, summary.Warnings);
            dynamic policy = CreatePolicy();

            // 1. Ensure Windows Firewall is enabled on all 3 profiles
            foreach (int p in AllProfiles)
            {
                if (!GetProfileBool(policy, "FirewallEnabled", p))
                    SetProfileBool(policy, "FirewallEnabled", p, true);
            }

            // 2. Remove existing KillSwitch rules and rebuild fresh whitelist
            RemoveGroupRules(policy);

            foreach (dynamic rule in whitelistRules)
            {
                policy.Rules.Add(rule);
                summary.WhitelistCreatedCount++;
            }

            // 3. Snapshot all enabled non-whitelist Outbound Allow rules and save merged backup BEFORE disabling
            CaptureAndDisableNonWhitelistOutboundAllowRules(policy, summary);

            // 4. Switch DefaultOutboundAction to Block on Domain, Private, Public
            foreach (int p in AllProfiles)
            {
                SetProfileInt(policy, "DefaultOutboundAction", p, NET_FW_ACTION_BLOCK);
            }

            return summary;
        }

        public static OperationSummary SweepNewOutboundAllowRules()
        {
            var summary = new OperationSummary();
            dynamic policy = CreatePolicy();

            foreach (int p in AllProfiles)
            {
                if (!GetProfileBool(policy, "FirewallEnabled", p)
                    || GetProfileInt(policy, "DefaultOutboundAction", p) != NET_FW_ACTION_BLOCK)
                {
                    return summary;
                }
            }

            CaptureAndDisableNonWhitelistOutboundAllowRules(policy, summary);
            return summary;
        }

        private static void CaptureAndDisableNonWhitelistOutboundAllowRules(dynamic policy, OperationSummary summary)
        {
            var captured = new List<RuleFingerprint>();
            var toDisable = new List<dynamic>();

            foreach (dynamic rule in policy.Rules)
            {
                string grp = rule.Grouping as string ?? "";
                if (string.Equals(grp, GroupName, StringComparison.Ordinal))
                    continue;

                if ((int)rule.Direction == NET_FW_RULE_DIR_OUT
                    && (int)rule.Action == NET_FW_ACTION_ALLOW
                    && (bool)rule.Enabled)
                {
                    captured.Add(RuleFingerprint.FromComRule(rule));
                    toDisable.Add(rule);
                }
            }

            if (toDisable.Count == 0)
                return;

            BackupStore.SaveMerged(captured);

            foreach (dynamic rule in toDisable)
            {
                string rname = (rule.Name as string ?? "(unnamed)").Replace("\r", "").Replace("\t", " ");
                try
                {
                    rule.Enabled = false;
                    summary.DisabledCount++;
                    if (summary.SweptRuleNames.Count < 10)
                        summary.SweptRuleNames.Add(rname);
                }
                catch (Exception ex)
                {
                    summary.FailedCount++;
                    summary.Warnings.Add("禁用规则失败 [" + rname + "]: " + ex.Message);
                }
            }
        }

        public static OperationSummary DisableProtection()
        {
            var summary = new OperationSummary();
            dynamic policy = CreatePolicy();

            // 1. Restore DefaultOutboundAction to Allow first so internet comes back immediately
            foreach (int p in AllProfiles)
            {
                SetProfileInt(policy, "DefaultOutboundAction", p, NET_FW_ACTION_ALLOW);
            }

            // 2. Restore backed-up rules
            if (File.Exists(BackupStore.BackupPath))
            {
                var backups = BackupStore.Load();
                var matchedIndices = new HashSet<int>();

                foreach (dynamic rule in policy.Rules)
                {
                    if ((int)rule.Direction != NET_FW_RULE_DIR_OUT
                        || (int)rule.Action != NET_FW_ACTION_ALLOW
                        || (bool)rule.Enabled)
                    {
                        continue;
                    }

                    for (int i = 0; i < backups.Count; i++)
                    {
                        if (backups[i].Matches(rule))
                        {
                            try
                            {
                                rule.Enabled = true;
                                summary.RestoredCount++;
                                matchedIndices.Add(i);
                            }
                            catch (Exception ex)
                            {
                                summary.FailedCount++;
                                string rname = (backups[i].Name ?? "").Replace("\r", "").Replace("\t", " ");
                                summary.Warnings.Add("还原规则失败 [" + rname + "]: " + ex.Message);
                            }
                            break;
                        }
                    }
                }

                var failedList = new List<RuleFingerprint>();
                for (int i = 0; i < backups.Count; i++)
                {
                    if (!matchedIndices.Contains(i))
                    {
                        // Check if rule was already enabled manually or vanished; only keep failed ones if restore threw
                    }
                }

                if (summary.FailedCount > 0)
                {
                    for (int i = 0; i < backups.Count; i++)
                    {
                        if (!matchedIndices.Contains(i))
                            failedList.Add(backups[i]);
                    }
                    BackupStore.SaveAtomic(BackupStore.FailedBackupPath, failedList);
                }

                BackupStore.DeleteIfExists(BackupStore.BackupPath);
            }

            // 3. Remove all whitelist rules
            RemoveGroupRules(policy);
            return summary;
        }

        public static OperationSummary UninstallAll()
        {
            var summary = DisableProtection();
            StartupManager.Disable();
            return summary;
        }

        private static void RemoveGroupRules(dynamic policy)
        {
            var namesToRemove = new List<string>();
            foreach (dynamic rule in policy.Rules)
            {
                string grp = rule.Grouping as string ?? "";
                if (string.Equals(grp, GroupName, StringComparison.Ordinal))
                {
                    string name = rule.Name as string;
                    if (!string.IsNullOrEmpty(name))
                        namesToRemove.Add(name);
                }
            }

            foreach (string name in namesToRemove)
            {
                try
                {
                    policy.Rules.Remove(name);
                }
                catch
                {
                    // Continue removing remaining rules
                }
            }
        }

        private static dynamic CreateBaseAllowRule(string displayName, int protocol)
        {
            dynamic rule = CreateRule();
            rule.Name = displayName;
            rule.Description = "Managed by FlClashKillSwitch";
            rule.Grouping = GroupName;
            rule.Direction = NET_FW_RULE_DIR_OUT;
            rule.Action = NET_FW_ACTION_ALLOW;
            rule.Profiles = NET_FW_PROFILE2_ALL;
            rule.Protocol = protocol;
            rule.Enabled = true;
            return rule;
        }

        private static dynamic BuildProgramAllowRule(string displayName, string exePath)
        {
            dynamic rule = CreateBaseAllowRule(displayName, NET_FW_IP_PROTOCOL_ANY);
            rule.ApplicationName = exePath;
            return rule;
        }

        private static dynamic BuildLocalAddressAllowRule(string displayName, string localAddr)
        {
            dynamic rule = CreateBaseAllowRule(displayName, NET_FW_IP_PROTOCOL_ANY);
            rule.LocalAddresses = localAddr;
            return rule;
        }

        private static dynamic BuildRemoteAddressAllowRule(string displayName, string remoteAddr)
        {
            dynamic rule = CreateBaseAllowRule(displayName, NET_FW_IP_PROTOCOL_ANY);
            rule.RemoteAddresses = remoteAddr;
            return rule;
        }

        private static dynamic BuildDhcpAllowRule()
        {
            // Must set Protocol = 17 (UDP) BEFORE LocalPorts / RemotePorts
            dynamic rule = CreateBaseAllowRule("KS - Allow DHCP", NET_FW_IP_PROTOCOL_UDP);
            rule.LocalPorts = "68";
            rule.RemotePorts = "67";
            rule.ApplicationName = @"%SystemRoot%\system32\svchost.exe";
            rule.ServiceName = "Dhcp";
            return rule;
        }

        private static dynamic BuildDhcpV6AllowRule()
        {
            // Must set Protocol = 17 (UDP) BEFORE LocalPorts / RemotePorts
            dynamic rule = CreateBaseAllowRule("KS - Allow DHCPv6", NET_FW_IP_PROTOCOL_UDP);
            rule.LocalPorts = "546";
            rule.RemotePorts = "547";
            rule.ApplicationName = @"%SystemRoot%\system32\svchost.exe";
            rule.ServiceName = "Dhcp";
            return rule;
        }

        private static dynamic BuildIcmpV6NdpAllowRule()
        {
            // Must set Protocol = 58 (ICMPv6) BEFORE IcmpTypesAndCodes
            // Restrict to System kernel NDP/SLAAC/MLD control messages on local link/multicast only (no Echo/TCP/UDP)
            dynamic rule = CreateBaseAllowRule("KS - Allow ICMPv6 NDP", NET_FW_IP_PROTOCOL_ICMPV6);
            rule.ApplicationName = "System";
            rule.IcmpTypesAndCodes = "131:*,132:*,133:*,134:*,135:*,136:*,143:*";
            rule.RemoteAddresses = "LocalSubnet,fe80::/10,ff02::/16";
            return rule;
        }
    }
}
