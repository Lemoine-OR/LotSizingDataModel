using System.Xml.Linq;
using System.Xml.Serialization;
using LotSizingDataModel.Core.LogicalModel;
using LotSizingDataModel.Core.PhysicalModel;
using LotSizingDataModel.Core.Relationships;
using LotSizingDataModel.Core.Validation;

namespace LotSizingDataModel.Core.Tests;

public sealed class PlantManufacturingTests
{
    [Theory]
    [InlineData("", false)]
    [InlineData("<manufacturedItemIds />", true)]
    [InlineData("<manufacturedItemIds><itemId>2</itemId></manufacturedItemIds>", true)]
    public void PlantXmlPreservesThePresenceOfADeclaration(string declaration, bool specified)
    {
        var plant = Read<Plant>($"<plant id=\"1\" name=\"Plant\">{declaration}</plant>");

        Assert.Equal(specified, plant.ManufacturedItemIdsSpecified);
        Assert.Equal(specified, Write(plant).Element("manufacturedItemIds") is not null);
        Assert.Equal(plant.ManufacturedItemIds, Read<Plant>(Write(plant).ToString()).ManufacturedItemIds);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData(" operationOrderConfirmed=\"true\"", true)]
    public void RoutingXmlPreservesReferenceOrderAndConfirmation(string confirmation, bool confirmed)
    {
        var routing = Read<ProductionRouting>($"""
            <productionRouting id="1" itemId="2" plantId="1" leadTime="0"{confirmation}>
              <workCenters>
                <workCenterReference plantId="1" workCenterId="4" />
                <workCenterReference plantId="1" workCenterId="3" />
              </workCenters>
            </productionRouting>
            """);

        Assert.Equal(confirmed, routing.OperationOrderConfirmed);
        Assert.Equal(new[] { 4, 3 }, routing.WorkCenters.Select(center => center.WorkCenterId));
        var written = Write(routing);
        Assert.Equal(confirmed ? "true" : null, (string?)written.Attribute("operationOrderConfirmed"));
        Assert.Equal(new[] { 4, 3 }, Read<ProductionRouting>(written.ToString()).WorkCenters.Select(center => center.WorkCenterId));
    }

    [Fact]
    public void ValidationChecksDeclaredArticlesAndAllowsLegacyRoutes()
    {
        var supplyChain = new SupplyChain(1);
        supplyChain.Items.Add(new Item(2, "Article", 0));
        var plant = new Plant(1, "Plant", new PlantWarehouse("Warehouse"));
        plant.AddWorkCenter(new WorkCenter(3, "Center"));
        supplyChain.Plants.Add(plant);
        var routing = new ProductionRouting(1, 2, 1, 0);
        routing.AddWorkCenter(3);
        supplyChain.ProductionRoutings.Add(routing);
        var validator = new SupplyChainValidator();

        Assert.DoesNotContain(validator.Validate(supplyChain), issue => issue.Code == "ROU011");
        plant.ManufacturedItemIdsSpecified = true;
        Assert.Contains(validator.Validate(supplyChain), issue => issue.Code == "ROU011");
        plant.ManufacturedItemIds.AddRange([2, 2, 9]);
        var issues = validator.Validate(supplyChain);
        Assert.DoesNotContain(issues, issue => issue.Code == "ROU011");
        Assert.Contains(issues, issue => issue.Code == "PHY003");
        Assert.Contains(issues, issue => issue.Code == "PHY002");
    }

    private static T Read<T>(string xml)
    {
        using var reader = new StringReader(xml);
        return (T)new XmlSerializer(typeof(T)).Deserialize(reader)!;
    }

    private static XElement Write<T>(T value)
    {
        using var writer = new StringWriter();
        new XmlSerializer(typeof(T)).Serialize(writer, value);
        return XElement.Parse(writer.ToString());
    }
}
