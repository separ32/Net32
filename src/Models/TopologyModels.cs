using System;
using System.Collections.Generic;
using Net32.Models;

namespace Net32.Models
{
    public class NodeProfile
    {
        public string ProfileFormatVersion { get; set; }
        public string GeneratedAt { get; set; }
        public string TopologyName { get; set; }
        public int NodeNumber { get; set; }
        public string NodeLabel { get; set; }
        public bool IsServer { get; set; }
        public bool UseWireless { get; set; }
        public ScenarioType Scenario { get; set; }
        public ConnectionTopology Topology { get; set; }
        public IpModePreference IpMode { get; set; }

        public string AssignedIp { get; set; }
        public string SubnetMask { get; set; }
        public string Gateway { get; set; }
        public string PrimaryDns { get; set; }
        public string SecondaryDns { get; set; }
        public string ServerIp { get; set; }
        public string Workgroup { get; set; }
        public bool SetPrivateProfile { get; set; }
        public bool ApplyWin7To11Fixes { get; set; }
        public bool EnableServices { get; set; }

        public NodeProfile()
        {
            ProfileFormatVersion = "1.0";
            GeneratedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            SubnetMask = "255.255.255.0";
            PrimaryDns = "8.8.8.8";
            SecondaryDns = "1.1.1.1";
            Workgroup = "WORKGROUP";
            SetPrivateProfile = true;
            ApplyWin7To11Fixes = true;
            EnableServices = true;
        }
    }

    public class TopologyPlanRequest
    {
        public string TopologyName { get; set; }
        public int TotalComputers { get; set; }
        public bool HasDedicatedServer { get; set; }
        public ConnectionTopology Topology { get; set; }
        public IpModePreference IpMode { get; set; }
        public string IpPrefix { get; set; }
        public int StartHostOctet { get; set; }
        public string GatewayOverride { get; set; }
        public string PrimaryDns { get; set; }
        public string SecondaryDns { get; set; }
        public string Workgroup { get; set; }
    }
}
