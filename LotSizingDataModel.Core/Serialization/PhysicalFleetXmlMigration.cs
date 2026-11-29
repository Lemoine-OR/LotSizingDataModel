using System;
using System.Linq;
using System.Text.Json;
using System.Xml.Linq;

namespace LotSizingDataModel.Core.Serialization;

public static class PhysicalFleetXmlMigration
{
    private const string LegacyTarget = "lotsizing-transport-fleet";

    /// <summary>Promotes optional legacy generator fleet data without writing to the source file.</summary>
    public static void Migrate(XElement root)
    {
        foreach (var resource in root.Descendants().Where(element =>
            element.Name.LocalName == "transportResource" && element.Parent?.Name.LocalName == "transportResources"))
        {
            var metadata = resource.Nodes().OfType<XProcessingInstruction>()
                .Where(node => node.Target == LegacyTarget).ToArray();
            var ns = resource.Name.Namespace;
            if (metadata.Length + resource.Elements(ns + "physicalFleet").Take(2).Count() > 1)
                throw new InvalidOperationException("Plusieurs définitions de la flotte physique sont présentes pour le même moyen.");
            if (metadata.Length == 0)
                continue;

            XElement fleet;
            try
            {
                using var document = JsonDocument.Parse(metadata[0].Data);
                var data = document.RootElement;
                fleet = new XElement(ns + "physicalFleet",
                    new XAttribute("vehicleCount", data.GetProperty("VehicleCount").GetInt32()),
                    new XAttribute("capacityPerVehicle", data.GetProperty("CapacityPerVehicle").GetDecimal()),
                    new XElement(ns + "initialAllocation", data.GetProperty("InitialAllocation").EnumerateArray().Select(row =>
                        new XElement(ns + "allocation", new XAttribute("count", row.GetProperty("Count").GetInt32()),
                            Reference(row.GetProperty("Warehouse"), ns + "warehouse")))),
                    new XElement(ns + "emptyMovements", data.GetProperty("EmptyMovements").EnumerateArray().Select(row =>
                        new XElement(ns + "movement", new XAttribute("duration", row.GetProperty("Duration").GetInt32()),
                            Reference(row.GetProperty("Origin"), ns + "origin"),
                            Reference(row.GetProperty("Destination"), ns + "destination")))));
            }
            catch (Exception error) when (error is JsonException or FormatException or InvalidOperationException
                or System.Collections.Generic.KeyNotFoundException)
            {
                throw new InvalidOperationException("Les anciennes données de flotte sont illisibles.", error);
            }
            metadata[0].ReplaceWith(fleet);
        }
    }

    private static XElement Reference(JsonElement value, XName name)
    {
        // Legacy generator SiteKind values are distinct from the official warehouse kind enum.
        var kind = value.GetProperty("Kind").GetInt32() switch
        {
            2 => "plantWarehouse",
            3 => "standaloneWarehouse",
            _ => throw new InvalidOperationException("Type d’entrepôt inconnu dans l’ancienne flotte.")
        };
        return new XElement(name, new XAttribute("kind", kind), new XAttribute("id", value.GetProperty("Id").GetInt32()));
    }
}
