using System;
using System.Collections.Generic;

namespace PRDTech.Diagnostico
{
    public enum Severity
    {
        Ok = 0,
        Warning = 1,
        Critical = 2
    }

    public class Finding
    {
        public string Category { get; set; }
        public string Title { get; set; }
        public string Detail { get; set; }
        public string Recommendation { get; set; }
        public Severity Severity { get; set; }
    }

    public class CategorySummary
    {
        public string Name { get; set; }
        public string Icon { get; set; }
        public string Headline { get; set; }
        public string Subtext { get; set; }
        public Severity Severity { get; set; }
        public int IssueCount { get; set; }
    }

    public class RamStickInfo
    {
        public string Slot { get; set; }
        public double CapacityGB { get; set; }
        public int ConfiguredClockMHz { get; set; }
        public int SpeedMHz { get; set; }
        public string Manufacturer { get; set; }
        public string DdrGeneration { get; set; }
    }

    public class GpuInfo
    {
        public string Name { get; set; }
        public string DriverVersion { get; set; }
        public string DriverDate { get; set; }
        public int DriverAgeMonths { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int RefreshRateHz { get; set; }
        public string Status { get; set; }
        public string NvidiaTempC { get; set; }
        public string NvidiaVramUsedMB { get; set; }
        public string NvidiaVramTotalMB { get; set; }
    }

    public class PhysicalDiskInfo
    {
        public string Name { get; set; }
        public string MediaType { get; set; }
        public string BusType { get; set; }
        public string HealthStatus { get; set; }
        public double SizeGB { get; set; }
        public string SmartTempC { get; set; }
        public string SmartWearPct { get; set; }
        public string SmartReadErrors { get; set; }
        public string SmartPowerOnHours { get; set; }
    }

    public class VolumeInfo
    {
        public string DriveLetter { get; set; }
        public string Label { get; set; }
        public string FileSystem { get; set; }
        public double TotalGB { get; set; }
        public double FreeGB { get; set; }
        public double UsedPct { get; set; }
    }

    public class ProcessRamInfo
    {
        public string Name { get; set; }
        public int Count { get; set; }
        public double RamMB { get; set; }
    }

    public class StartupItemInfo
    {
        public string Source { get; set; }
        public string Name { get; set; }
        public string Command { get; set; }
        public bool Enabled { get; set; }
    }

    public class CleanupTargetInfo
    {
        public string Label { get; set; }
        public string Path { get; set; }
        public double SizeMB { get; set; }
        public bool SafeAutoNote { get; set; }
    }

    public class EventIssueInfo
    {
        public string Time { get; set; }
        public string Source { get; set; }
        public int EventId { get; set; }
        public string Message { get; set; }
    }

    public class DeviceErrorInfo
    {
        public string Name { get; set; }
        public int ErrorCode { get; set; }
        public string DeviceId { get; set; }
    }

    public class HookAppInfo
    {
        public string Category { get; set; }
        public string Processes { get; set; }
        public double RamMB { get; set; }
    }

    public class NetworkAdapterInfo
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public string AdapterKind { get; set; }
        public double SpeedMbps { get; set; }
        public string DnsServers { get; set; }
        public string DnsProviderHint { get; set; }
        public string GatewayIp { get; set; }
    }

    public class BloatAppInfo
    {
        public string Name { get; set; }
        public string Category { get; set; }
        public string Source { get; set; }
    }

    public class DiagnosticReport
    {
        public string AppVersion { get; set; }
        public DateTime CollectedAt { get; set; }
        public string ComputerName { get; set; }
        public string UserName { get; set; }
        public bool IsAdmin { get; set; }

        // Sistema
        public string OsCaption { get; set; }
        public string OsDisplayVersion { get; set; }
        public string OsBuild { get; set; }
        public string OsArch { get; set; }
        public double UptimeHours { get; set; }
        public string UptimeFormatted { get; set; }
        public bool IsLaptop { get; set; }
        public string BatterySummary { get; set; }
        public int BatteryDesignMWh { get; set; }
        public int BatteryFullChargeMWh { get; set; }
        public double BatteryHealthPct { get; set; }
        public int BatteryCycleCount { get; set; }

        // Seguranca & Updates
        public string AntivirusName { get; set; }
        public bool AntivirusActive { get; set; }
        public string LastWindowsUpdateDate { get; set; }
        public int DaysSinceLastUpdate { get; set; }

        // Hardware, Firmware & Monitor
        public string Motherboard { get; set; }
        public string BiosVersion { get; set; }
        public string BiosDate { get; set; }
        public int BiosAgeYears { get; set; }
        public string BootMode { get; set; }
        public string SecureBootState { get; set; }
        public string TpmState { get; set; }
        public string CpuName { get; set; }
        public int CpuCores { get; set; }
        public int CpuThreads { get; set; }
        public int CpuMaxClockMHz { get; set; }
        public int CpuLoadPct { get; set; }
        public bool VirtualizationEnabled { get; set; }

        public double RamTotalGB { get; set; }
        public double RamUsedGB { get; set; }
        public double RamFreeGB { get; set; }
        public double RamUsedPct { get; set; }
        public List<RamStickInfo> RamSticks { get; set; }

        public List<GpuInfo> Gpus { get; set; }
        public int MonitorCurrentHz { get; set; }
        public int MonitorMaxSupportedHz { get; set; }
        public string MonitorResolution { get; set; }
        public bool HasBasicDisplayAdapter { get; set; }

        public List<PhysicalDiskInfo> PhysicalDisks { get; set; }
        public List<VolumeInfo> Volumes { get; set; }
        public string SystemDriveMediaType { get; set; }
        public bool HasHiberfil { get; set; }
        public double HiberfilGB { get; set; }
        public string SsdTrimState { get; set; }
        public double PagefileTotalGB { get; set; }

        // Configuracoes, Efeitos Visuais, Debloat e Jogos
        public string ActivePowerPlan { get; set; }
        public string FastStartupState { get; set; }
        public string GameModeState { get; set; }
        public string GameDvrState { get; set; }
        public string HagsState { get; set; }
        public string EdgeBackgroundState { get; set; }
        public string MouseAccelState { get; set; }
        public string StorageSenseState { get; set; }
        public string TransparencyState { get; set; }
        public string VisualEffectsMode { get; set; }
        public bool WindowAnimationsEnabled { get; set; }
        public bool FontSmoothingEnabled { get; set; }
        public string VisualEffectsGainNote { get; set; }
        public string BackgroundAppsPolicy { get; set; }
        public string WindowsSuggestionsState { get; set; }
        public List<BloatAppInfo> DetectedBloatApps { get; set; }
        public string TelemetryServiceState { get; set; }
        public string VbsStatus { get; set; }

        // Processos, Boot, Limpeza e Rede
        public int TotalProcessCount { get; set; }
        public List<ProcessRamInfo> TopProcessesByRam { get; set; }
        public List<StartupItemInfo> StartupItems { get; set; }
        public List<CleanupTargetInfo> CleanupTargets { get; set; }
        public double TotalSafeCleanupMB { get; set; }
        public List<HookAppInfo> DetectedHooks { get; set; }
        public List<NetworkAdapterInfo> NetworkAdapters { get; set; }
        public string WifiBand { get; set; }
        public int WifiSignalPct { get; set; }
        public string GatewayPingSummary { get; set; }
        public double GatewayPingAvgMs { get; set; }
        public int GatewayPingLossPct { get; set; }
        public bool ProxyEnabled { get; set; }

        // Saude e Estabilidade (Logs)
        public bool EventLogAccessible { get; set; }
        public string EventLogNote { get; set; }
        public int BsodCount30d { get; set; }
        public int WheaCount30d { get; set; }
        public int UnexpectedShutdownCount30d { get; set; }
        public int GpuTdrCount30d { get; set; }
        public int DiskErrorCount30d { get; set; }
        public int MinidumpCount { get; set; }
        public string LatestMinidump { get; set; }
        public List<EventIssueInfo> RecentCriticalEvents { get; set; }
        public List<DeviceErrorInfo> DeviceErrors { get; set; }

        // Analise (Semaforo - Sem IA)
        public int HealthScore { get; set; }
        public string OverallLabel { get; set; }
        public Severity OverallSeverity { get; set; }
        public List<CategorySummary> Categories { get; set; }
        public List<Finding> Findings { get; set; }

        public DiagnosticReport()
        {
            AppVersion = "0.2.0";
            CollectedAt = DateTime.Now;
            DaysSinceLastUpdate = -1;
            BatteryHealthPct = -1;
            BiosAgeYears = -1;
            PagefileTotalGB = -1;
            WifiSignalPct = -1;
            GatewayPingAvgMs = -1;
            GatewayPingLossPct = -1;
            FontSmoothingEnabled = true;
            WindowAnimationsEnabled = true;
            BootMode = "Desconhecido";
            SecureBootState = "Desconhecido";
            TpmState = "Desconhecido";
            SsdTrimState = "Desconhecido";
            FastStartupState = "Desconhecido";
            VisualEffectsMode = "Desconhecido";
            BackgroundAppsPolicy = "Desconhecido";
            WindowsSuggestionsState = "Desconhecido";
            RamSticks = new List<RamStickInfo>();
            Gpus = new List<GpuInfo>();
            PhysicalDisks = new List<PhysicalDiskInfo>();
            Volumes = new List<VolumeInfo>();
            TopProcessesByRam = new List<ProcessRamInfo>();
            StartupItems = new List<StartupItemInfo>();
            CleanupTargets = new List<CleanupTargetInfo>();
            DetectedHooks = new List<HookAppInfo>();
            DetectedBloatApps = new List<BloatAppInfo>();
            NetworkAdapters = new List<NetworkAdapterInfo>();
            RecentCriticalEvents = new List<EventIssueInfo>();
            DeviceErrors = new List<DeviceErrorInfo>();
            Categories = new List<CategorySummary>();
            Findings = new List<Finding>();
        }
    }
}
