using System.Xml.Serialization;

namespace LotSizingDataModel.Solution;

public sealed partial class LotSizingSolution
{
    /// <summary>Vehicle counts for fleet departures and closing stocks.</summary>
    [XmlArray("physicalFleetDecisions"), XmlArrayItem("decision")]
    public List<PhysicalFleetDecision> PhysicalFleetDecisions { get; set; } = new();

    /// <summary>Omits fleet decisions from older solutions with no physical fleet.</summary>
    public bool ShouldSerializePhysicalFleetDecisions() => PhysicalFleetDecisions.Count > 0;
}

/// <summary>Vehicle count at a stable mathematical coordinate.</summary>
[Serializable]
public sealed class PhysicalFleetDecision
{
    [XmlAttribute("domainKey")]
    public string DomainKey { get; set; } = "";

    [XmlAttribute("vehicleCount")]
    public int VehicleCount { get; set; }
}
