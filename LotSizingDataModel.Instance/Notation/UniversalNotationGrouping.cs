namespace LotSizingDataModel.Instance.Notation;

/// <summary>A group of canonical beta tokens in the structured notation.</summary>
public sealed record UniversalNotationBetaGroup(string Key, IReadOnlyList<string> Tokens);

public static partial class UniversalNotationRenderer
{
    // Enumeration order is the canonical v3 group order.
    private enum BetaGroup
    {
        Demand,
        Production,
        Inventory,
        Purchasing,
        Transport,
        Finance,
        Capacity,
        Scheduling,
        Distribution,
        Network,
        Economics
    }

    /// <summary>Groups beta tokens by stable key without changing their meaning or vocabulary.</summary>
    public static IReadOnlyList<UniversalNotationBetaGroup> GroupBeta(UniversalNotationBeta beta)
    {
        ArgumentNullException.ThrowIfNull(beta);
        var tokens = beta.Features.OrderBy(feature => (int)feature)
            .Select(feature => (Group: Group(feature), Token: UniversalNotationTokenCatalog.GetFeatureToken(feature)))
            .Concat(beta.SemanticConditions.OrderBy(condition => (int)condition)
                .Select(condition => (Group: Group(condition), Token: UniversalNotationTokenCatalog.GetSemanticConditionToken(condition))))
            .Concat(beta.TemporalQualifiers.OrderBy(qualifier => (int)qualifier.Parameter)
                .Select(qualifier => (Group: Group(qualifier.Parameter), Token: UniversalNotationTokenCatalog.GetTemporalQualifierToken(qualifier))));

        return Array.AsReadOnly(tokens.GroupBy(token => token.Group)
            .OrderBy(group => group.Key)
            .Select(group => new UniversalNotationBetaGroup(group.Key.ToString(),
                Array.AsReadOnly(group.Select(token => token.Token).ToArray())))
            .ToArray());
    }

    private static string RenderStructuredBeta(UniversalNotationBeta beta)
    {
        var groups = GroupBeta(beta);
        return groups.Count == 0 ? "None"
            : string.Join(";", groups.Select(group => $"{group.Key}[{string.Join(",", group.Tokens)}]"));
    }

    private static BetaGroup Group(UniversalNotationFeature feature) => feature switch
    {
        UniversalNotationFeature.Demand or
        UniversalNotationFeature.DeterministicDemand or
        UniversalNotationFeature.TimeVaryingDemand or
        UniversalNotationFeature.Backlogging or
        UniversalNotationFeature.LostSales => BetaGroup.Demand,
        UniversalNotationFeature.Production or
        UniversalNotationFeature.SetupCost or
        UniversalNotationFeature.SetupTime or
        UniversalNotationFeature.StartUpCost or
        UniversalNotationFeature.ProductionLeadTime or
        UniversalNotationFeature.StartUpTime or
        UniversalNotationFeature.MinimumLotSize or
        UniversalNotationFeature.MaximumLotSize or
        UniversalNotationFeature.LotSizeMultiple => BetaGroup.Production,
        UniversalNotationFeature.InitialInventory or
        UniversalNotationFeature.SafetyStock => BetaGroup.Inventory,
        UniversalNotationFeature.Purchasing or
        UniversalNotationFeature.SupplierLeadTime => BetaGroup.Purchasing,
        UniversalNotationFeature.Transportation or
        UniversalNotationFeature.TransportLeadTime or
        UniversalNotationFeature.PhysicalFleet or
        UniversalNotationFeature.EmptyFleetMovement or
        UniversalNotationFeature.EmptyFleetMovementCost => BetaGroup.Transport,
        UniversalNotationFeature.FinancialConstraint or
        UniversalNotationFeature.CashFlow or
        UniversalNotationFeature.MinimumCashBalance => BetaGroup.Finance,
        UniversalNotationFeature.UncapacitatedProduction or
        UniversalNotationFeature.ProductionCapacity or
        UniversalNotationFeature.SharedProductionCapacity or
        UniversalNotationFeature.TimeVaryingProductionCapacity or
        UniversalNotationFeature.SupplierCapacity or
        UniversalNotationFeature.TransportCapacity or
        UniversalNotationFeature.WarehouseCapacity or
        UniversalNotationFeature.AdditionalProductionCapacity or
        UniversalNotationFeature.AdditionalWarehouseCapacity or
        UniversalNotationFeature.AdditionalTransportCapacity or
        UniversalNotationFeature.MixedCapacityLimits => BetaGroup.Capacity,
        UniversalNotationFeature.IntegratedScheduling or
        UniversalNotationFeature.BigBucketScheduling or
        UniversalNotationFeature.SmallBucketScheduling or
        UniversalNotationFeature.MacroMicroScheduling or
        UniversalNotationFeature.InitialSetupState or
        UniversalNotationFeature.SetupCarryOver or
        UniversalNotationFeature.SequenceDependentChangeoverTime or
        UniversalNotationFeature.SequenceDependentChangeoverCost or
        UniversalNotationFeature.MaximumSetupCount or
        UniversalNotationFeature.SingleSchedulingResource or
        UniversalNotationFeature.SmallBucketAllOrNothingProduction or
        UniversalNotationFeature.SmallBucketContinuousProduction or
        UniversalNotationFeature.AtMostOneProducedItemPerBucket or
        UniversalNotationFeature.AtMostTwoProducedItemsPerBucket or
        UniversalNotationFeature.AtMostOneSetupTransitionPerBucket or
        UniversalNotationFeature.ExplicitMicroPeriodGrid or
        UniversalNotationFeature.VariableLengthMicroPeriods or
        UniversalNotationFeature.FixedLengthMicroPeriods or
        UniversalNotationFeature.SingleItemPerMicroPeriod or
        UniversalNotationFeature.MultipleItemsPerMicroPeriod or
        UniversalNotationFeature.VariableMicroPeriodCount or
        UniversalNotationFeature.SetupCarryOverForbidden or
        UniversalNotationFeature.GroupingConstraint or
        UniversalNotationFeature.ProductionSetupFamily or
        UniversalNotationFeature.ProductionSetupFamilyTime or
        UniversalNotationFeature.ConfirmedOperationOrder => BetaGroup.Scheduling,
        UniversalNotationFeature.Distribution => BetaGroup.Distribution,
        UniversalNotationFeature.ClosedLoopReturns => BetaGroup.Network,
        _ => throw new ArgumentOutOfRangeException(nameof(feature), feature, "No structured beta group is registered.")
    };

    private static BetaGroup Group(UniversalTemporalParameter parameter) => parameter switch
    {
        UniversalTemporalParameter.Demand => BetaGroup.Demand,
        UniversalTemporalParameter.SetupCost or
        UniversalTemporalParameter.ProductionCost or
        UniversalTemporalParameter.MinimumLotSize or
        UniversalTemporalParameter.StartUpTime or
        UniversalTemporalParameter.MaximumLotSize => BetaGroup.Production,
        UniversalTemporalParameter.HoldingCost => BetaGroup.Inventory,
        UniversalTemporalParameter.ProductionCapacity or
        UniversalTemporalParameter.SupplierCapacity => BetaGroup.Capacity,
        _ => throw new ArgumentOutOfRangeException(nameof(parameter), parameter, "No structured beta group is registered.")
    };

    private static BetaGroup Group(UniversalSemanticCondition condition) => condition switch
    {
        UniversalSemanticCondition.NonSpeculativeProductionHoldingCosts => BetaGroup.Economics,
        UniversalSemanticCondition.ZeroOrFullCapacityProduction => BetaGroup.Production,
        _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, "No structured beta group is registered.")
    };
}
