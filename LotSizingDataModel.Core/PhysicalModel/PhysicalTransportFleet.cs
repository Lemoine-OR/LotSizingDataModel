using System;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace LotSizingDataModel.Core.PhysicalModel;

/// <summary>Optional physical fleet data for an instance. Planning capacity is defined separately.</summary>
[Serializable]
public sealed class PhysicalTransportFleet
{
    [XmlAttribute("vehicleCount")]
    public int VehicleCount { get; set; }

    [XmlAttribute("capacityPerVehicle")]
    public decimal CapacityPerVehicle { get; set; }

    [XmlArray("initialAllocation"), XmlArrayItem("allocation")]
    public List<PhysicalFleetAllocation> InitialAllocation { get; set; } = new();

    [XmlArray("emptyMovements"), XmlArrayItem("movement")]
    public List<PhysicalFleetMovement> EmptyMovements { get; set; } = new();
}

[Serializable]
public sealed class PhysicalFleetAllocation
{
    [XmlElement("warehouse")]
    public WarehouseReference? Warehouse { get; set; }

    [XmlAttribute("count")]
    public int Count { get; set; }
}

[Serializable]
public sealed class PhysicalFleetMovement
{
    [XmlElement("origin")]
    public WarehouseReference? Origin { get; set; }

    [XmlElement("destination")]
    public WarehouseReference? Destination { get; set; }

    [XmlAttribute("duration")]
    public int Duration { get; set; }

    /// <summary>Optional cost for moving one vehicle along this directed empty route.</summary>
    [XmlIgnore]
    public decimal? CostPerVehicle { get; set; }

    [XmlAttribute("costPerVehicle")]
    public decimal SerializedCostPerVehicle
    {
        get => CostPerVehicle.GetValueOrDefault();
        set => CostPerVehicle = value;
    }

    public bool ShouldSerializeSerializedCostPerVehicle() => CostPerVehicle.HasValue;
}

public sealed partial class TransportResource
{
    [XmlElement("physicalFleet")]
    public PhysicalTransportFleet? PhysicalFleet { get; set; }
}
