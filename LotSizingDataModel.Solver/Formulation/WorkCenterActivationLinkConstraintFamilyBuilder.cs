using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LotSizingDataModel.Core.Querying;
using LotSizingDataModel.Core.Relationships;
using LotSizingDataModel.Instance;
using LotSizingDataModel.Solver.Building;
using LotSizingDataModel.Solver.Mapping;
using LotSizingDataModel.Solver.Modeling;

namespace LotSizingDataModel.Solver.Formulation;

/// <summary>
/// Links work-center production load to binary work-center activation.
/// </summary>
public sealed class WorkCenterActivationLinkConstraintFamilyBuilder :
    StandardLotSizingConstraintFamilyBuilderBase
{
    /// <summary>Gets the family identifier.</summary>
    public override string ConstraintFamilyId => "workCenterActivationLink";

    /// <summary>Determines whether the family is enabled.</summary>
    public override bool IsEnabled(
        LotSizingInstance instance,
        StandardLotSizingFormulationOptions options)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(options);

        return options.IncludeResourceActivation &&
            StandardFormulationResourceEnumerator
                .EnumerateWorkCenters(instance.SupplyChain)
                .Any(entry =>
                    entry.WorkCenter.FixedUsageCost is not null);
    }

    /// <summary>Builds work-center activation-link constraints.</summary>
    protected override ValueTask BuildConstraintsAsync(
        LotSizingInstance instance,
        MathematicalModelBuildContext context,
        StandardLotSizingFormulationOptions options,
        CancellationToken cancellationToken)
    {
        var queries = new SupplyChainQueries(instance.SupplyChain);
        var estimator = new GenericProductionSetupBigMEstimator();

        foreach (var entry in StandardFormulationResourceEnumerator
                     .EnumerateWorkCenters(instance.SupplyChain))
        {
            if (entry.WorkCenter.FixedUsageCost is null)
            {
                continue;
            }

            for (int period = 1; period <= instance.PlanningHorizon; period++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var maximum = entry.WorkCenter.GetProductionCapacity(period);

                var expression = new LinearExpressionBuilder();
                var activation = context.GetVariable(new MathematicalDomainKeyBuilder(
                        MathematicalDecisionCategory.WorkCenterActivation)
                    .Add(MathematicalDomainKeySegment.Plant, entry.PlantId)
                    .Add(MathematicalDomainKeySegment.WorkCenter, entry.WorkCenter.Id)
                    .Add(MathematicalDomainKeySegment.Period, period)
                    .Build());

                foreach (ProductionRouting routing
                         in instance.SupplyChain.ProductionRoutings)
                {
                    var reference =
                        routing.WorkCenters.FirstOrDefault(candidate =>
                            candidate.PlantId == entry.PlantId &&
                            candidate.WorkCenterId == entry.WorkCenter.Id);

                    if (reference is null)
                    {
                        continue;
                    }

                    ProductionCharacteristic characteristic =
                        queries.GetRequiredProductionCharacteristic(
                            routing.ItemId,
                            reference);

                    var production = context.GetVariable(
                        StandardFormulationVariableKeyFactory.CreateProductionKey(routing.Id, period));
                    var unitLoad = characteristic.UnitCapacityConsumption?[period] ?? 1.0;
                    if (maximum.HasValue && unitLoad > 0)
                    {
                        expression.Add(production, unitLoad);
                    }
                    else
                    {
                        var bound = estimator.Estimate(instance, routing, period, options);
                        AddConstraint(context,
                            $"workCenterActivationQuantity_p{entry.PlantId}_w{entry.WorkCenter.Id}_r{routing.Id}_t{period}",
                            new LinearExpressionBuilder().Add(production).Subtract(activation, bound.Value).Build(),
                            MathematicalConstraintSense.LessThanOrEqual, 0.0,
                            description: $"Production requires activation. Big-M={bound.Value:G17}. {bound.Source}");
                    }
                }

                if (maximum is not double limit)
                    continue;

                expression.Subtract(activation, limit);
                AddConstraint(
                    context,
                    $"workCenterActivationLink_p{entry.PlantId}" +
                    $"_w{entry.WorkCenter.Id}_t{period}",
                    expression.Build(),
                    MathematicalConstraintSense.LessThanOrEqual,
                    0.0,
                    description:
                        "Work-center production load requires activation.");
            }
        }

        return ValueTask.CompletedTask;
    }
}
