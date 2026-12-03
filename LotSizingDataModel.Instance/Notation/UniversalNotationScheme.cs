namespace LotSizingDataModel.Instance.Notation;

/// <summary>
/// Identifies the versioned LotSizingDataModel universal notation scheme.
/// </summary>
public static class UniversalNotationScheme
{
    public const string Id = "LSDM";
    public const string CurrentVersion = "1";
    public const string ExtendedVersion = "2";
    public const string StructuredVersion = "3";

    public static bool IsSupported(string version)
    {
        return version is CurrentVersion or ExtendedVersion or StructuredVersion;
    }

    internal static bool SupportsExtendedFeatures(string version) =>
        version is ExtendedVersion or StructuredVersion;

    internal static bool RequiresExtendedVersion(UniversalNotationFeature feature) =>
        feature is UniversalNotationFeature.PhysicalFleet or UniversalNotationFeature.EmptyFleetMovement
            or UniversalNotationFeature.EmptyFleetMovementCost or UniversalNotationFeature.CashFlow
            or UniversalNotationFeature.MinimumCashBalance or UniversalNotationFeature.ConfirmedOperationOrder
            or UniversalNotationFeature.ClosedLoopReturns or UniversalNotationFeature.MixedCapacityLimits;

    /// <summary>Extends a validated classification with features present in the instance.</summary>
    public static UniversalLotSizingNotation Extend(UniversalLotSizingNotation baseline, LotSizingInstance instance) =>
        Extend(baseline, instance, ExtendedVersion);

    /// <summary>Extends a validated classification using the requested extended scheme.</summary>
    public static UniversalLotSizingNotation Extend(UniversalLotSizingNotation baseline, LotSizingInstance instance, string schemeVersion)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(instance);
        if (!SupportsExtendedFeatures(schemeVersion))
            throw new NotSupportedException($"Universal notation scheme version '{schemeVersion}' does not support extended features.");
        var chain = instance.SupplyChain;
        var fleets = chain.TransportResources.Select(resource => resource.PhysicalFleet).OfType<LotSizingDataModel.Core.PhysicalModel.PhysicalTransportFleet>().ToArray();
        var features = baseline.Beta.Features.Where(feature => !RequiresExtendedVersion(feature)).ToList();
        if (fleets.Length > 0)
            features.Add(UniversalNotationFeature.PhysicalFleet);
        if (fleets.Any(fleet => fleet.EmptyMovements.Count > 0))
            features.Add(UniversalNotationFeature.EmptyFleetMovement);
        if (fleets.Any(fleet => fleet.EmptyMovements.Any(movement => movement.CostPerVehicle.HasValue)))
            features.Add(UniversalNotationFeature.EmptyFleetMovementCost);
        if (chain.CashFlowPolicy is { } cash)
        {
            features.Add(UniversalNotationFeature.CashFlow);
            if (cash.EnforceMinimumCashBalance)
                features.Add(UniversalNotationFeature.MinimumCashBalance);
        }
        if (chain.ProductionRoutings.Any(route => route.OperationOrderConfirmed && route.WorkCenters.Count > 1))
            features.Add(UniversalNotationFeature.ConfirmedOperationOrder);
        if (instance.HasClosedLoopReturnStreams)
            features.Add(UniversalNotationFeature.ClosedLoopReturns);
        var capacitySeries = chain.WorkCenters.Select(resource => resource.CapacityConstraint)
            .Concat(chain.Warehouses.Select(resource => resource.CapacityConstraint))
            .Concat(chain.Inventories.Select(inventory => inventory.CapacityConstraint));
        if (capacitySeries.Any(series => series is not null &&
            series.Values.Any(double.IsPositiveInfinity) && series.Values.Any(double.IsFinite)))
            features.Add(UniversalNotationFeature.MixedCapacityLimits);
        return new UniversalLotSizingNotation(baseline.Alpha,
            new UniversalNotationBeta(features, baseline.Beta.TemporalQualifiers, baseline.Beta.SemanticConditions),
            baseline.Gamma, schemeVersion);
    }
}
