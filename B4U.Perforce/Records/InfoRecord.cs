using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace B4U.Perforce.Records;

public class InfoRecord
{
    public string ServerId { get; set; } = string.Empty;
    public string AllowFetch { get; set; } = string.Empty;
    public string AllowPush { get; set; } = string.Empty;
    public string AllowStreamSpecInteg { get; set; } = string.Empty;
    public string CaseHandling { get; set; } = string.Empty;
    public string ChangeServer { get; set; } = string.Empty;
    public string ClientAddress { get; set; } = string.Empty;
    public string ClientCase { get; set; } = string.Empty;
    public string ClientCwd { get; set; } = string.Empty;
    public string ClientHost { get; set; } = string.Empty;
    public string ClientLock { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string ClientRoot { get; set; } = string.Empty;
    public string ClientStream { get; set; } = string.Empty;
    public string ExtensionsSupport { get; set; } = string.Empty;
    public string ExternalAuth { get; set; } = string.Empty;
    public string LbrReplication { get; set; } = string.Empty;
    public string LdapAuth { get; set; } = string.Empty;
    public string MaxParallel { get; set; } = string.Empty;
    public string MemoryManager { get; set; } = string.Empty;
    public string Monitor { get; set; } = string.Empty;
    public string ParentViewDefault { get; set; } = string.Empty;
    public string PeerAddress { get; set; } = string.Empty;
    public string Replica { get; set; } = string.Empty;
    public string ResourcePressureCpu { get; set; } = string.Empty;
    public string ResourcePressureLastUpdate { get; set; } = string.Empty;
    public string ResourcePressureMem { get; set; } = string.Empty;
    public string Security { get; set; } = string.Empty;
    public string ServerAddress { get; set; } = string.Empty;
    public string ServerCertExpires { get; set; } = string.Empty;
    public string ServerCluster { get; set; } = string.Empty;
    public string ServerDate { get; set; } = string.Empty;
    public string ServerEncryption { get; set; } = string.Empty;
    public string ServerLicense { get; set; } = string.Empty;
    public string ServerName { get; set; } = string.Empty;
    public string ServerRoot { get; set; } = string.Empty;
    public string ServerServices { get; set; } = string.Empty;
    public string ServerUptime { get; set; } = string.Empty;
    public string ServerVersion { get; set; } = string.Empty;
    public string SsoAuth { get; set; } = string.Empty;
    public string TransportInfo { get; set; } = string.Empty;
    public string Tzoffset { get; set; } = string.Empty;
    public string UnloadSupport { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
}