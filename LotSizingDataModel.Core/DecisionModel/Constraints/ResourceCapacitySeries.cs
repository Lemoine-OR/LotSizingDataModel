using System;
using System.Linq;
using System.Xml.Serialization;

namespace LotSizingDataModel.Core.DecisionModel.Constraints;

/// <summary>XML capacity series for work centers and warehouses, with INF for unbounded periods.</summary>
public sealed class ResourceCapacitySeries
{
    /// <summary>Capacity values in planning-period order.</summary>
    [XmlElement("values")]
    public double[] Values { get; set; } = [];

    internal static ResourceCapacitySeries? FromConstraint(CapacityConstraint? constraint) =>
        constraint is null ? null : new ResourceCapacitySeries { Values = constraint.Values.ToArray() };

    internal CapacityConstraint ToConstraint()
    {
        var constraint = new CapacityConstraint(Values.Length);
        for (int index = 0; index < Values.Length; index++)
        {
            double maximum = Values[index];
            if (double.IsPositiveInfinity(maximum))
                constraint.Values.SetUnboundedCapacityPeriod(index + 1);
            else
                constraint.SetMaximumCapacity(index + 1, maximum);
        }
        return constraint;
    }
}