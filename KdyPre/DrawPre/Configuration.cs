using Dalamud.Configuration;

namespace DrawPre;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool AutoStartReplay { get; set; }
    public bool RecordPositions { get; set; } = true;
    public bool RecordStatuses { get; set; } = true;
    public int PositionIntervalMs { get; set; } = 200;
    public string ExportDirectory { get; set; } = "";
}
