using LotSizingDataModel.Core.PhysicalModel;
using LotSizingDataModel.Instance;
using LotSizingDataModel.Solver.Building;
using LotSizingDataModel.Solver.Mapping;
using LotSizingDataModel.Solver.Modeling;

namespace LotSizingDataModel.Solver.Formulation;

internal static class PhysicalFleetFormulation
{
    private readonly record struct Site(WarehouseReferenceKind Kind, int Id)
    {
        internal Site(WarehouseReference reference) : this(reference.Kind, reference.ReferenceId) { }
        public override string ToString() => $"{(int)Kind}_{Id}";
    }

    private sealed record Trip(Site Origin, Site Destination, int Duration, AssignedTransportLane? Lane, decimal Cost)
    {
        internal string Label => Lane is null ? $"empty_{Origin}_{Destination}" : $"loaded_l{Lane.Id}";
    }

    private static bool Enabled(LotSizingInstance instance, StandardLotSizingFormulationOptions options) =>
        options.IncludeTransport && instance.SupplyChain.TransportResources.Any(resource => resource.PhysicalFleet is not null);

    private static IEnumerable<Trip> Trips(LotSizingInstance instance, TransportResource resource, PhysicalTransportFleet fleet)
    {
        foreach (var lane in instance.SupplyChain.GetTransportLanes(resource.Id))
            yield return new(new(lane.Origin), new(lane.Destination), lane.LeadTime, lane, 0);
        foreach (var move in fleet.EmptyMovements)
            yield return new(new(move.Origin!), new(move.Destination!), move.Duration, null, move.CostPerVehicle ?? 0);
    }

    private static string Key(TransportResource resource, string label, int period) =>
        $"fleet_r{resource.Id}_{label}_t{period}";

    private static string DomainKey(string name) => $"{MathematicalDecisionCategory.PhysicalFleet}|coordinate={name}";

    private static string FlowKey(TransportResource resource, AssignedTransportLane lane, int item, int period)
    {
        var key = new MathematicalDomainKeyBuilder(MathematicalDecisionCategory.Transport)
            .Add(MathematicalDomainKeySegment.Item, item).Add(MathematicalDomainKeySegment.TransportResource, resource.Id);
        StandardFormulationDomainKeyFactory.AddOriginWarehouse(key, lane.Origin);
        StandardFormulationDomainKeyFactory.AddDestinationWarehouse(key, lane.Destination);
        return key.Add(MathematicalDomainKeySegment.Period, period).Build();
    }

    internal sealed class Variables : StandardLotSizingVariableFamilyBuilderBase
    {
        public override string FamilyId => "physicalFleet";
        public override bool IsEnabled(LotSizingInstance instance, StandardLotSizingFormulationOptions options) => Enabled(instance, options);
        protected override ValueTask BuildFamilyAsync(LotSizingInstance instance, MathematicalModelBuildContext context,
            StandardLotSizingFormulationOptions options, CancellationToken cancellationToken)
        {
            foreach (var resource in instance.SupplyChain.TransportResources)
            {
                if (resource.PhysicalFleet is not { } fleet) continue;
                var trips = Trips(instance, resource, fleet).ToArray();
                var sites = trips.SelectMany(trip => new[] { trip.Origin, trip.Destination })
                    .Concat(fleet.InitialAllocation.Select(row => new Site(row.Warehouse!))).Distinct().ToArray();
                for (var period = 1; period <= instance.PlanningHorizon; period++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    foreach (var label in trips.Select(trip => trip.Label).Concat(sites.Select(site => $"stock_{site}")))
                    {
                        var key = Key(resource, label, period);
                        context.AddVariable(key, DomainKey(key), MathematicalVariableType.Integer, 0, fleet.VehicleCount);
                    }
                }
            }
            return ValueTask.CompletedTask;
        }
    }

    internal sealed class Constraints : StandardLotSizingConstraintFamilyBuilderBase
    {
        public override string ConstraintFamilyId => "physicalFleet";
        public override bool IsEnabled(LotSizingInstance instance, StandardLotSizingFormulationOptions options) => Enabled(instance, options);
        protected override ValueTask BuildConstraintsAsync(LotSizingInstance instance, MathematicalModelBuildContext context,
            StandardLotSizingFormulationOptions options, CancellationToken cancellationToken)
        {
            foreach (var resource in instance.SupplyChain.TransportResources)
            {
                if (resource.PhysicalFleet is not { } fleet) continue;
                var trips = Trips(instance, resource, fleet).ToArray();
                var initial = fleet.InitialAllocation.ToDictionary(row => new Site(row.Warehouse!), row => row.Count);
                var sites = trips.SelectMany(trip => new[] { trip.Origin, trip.Destination }).Concat(initial.Keys).Distinct().ToArray();
                var outbound = trips.ToLookup(trip => trip.Origin);
                var inbound = trips.ToLookup(trip => trip.Destination);
                var characteristics = instance.SupplyChain.TransportCharacteristics.Where(item => item.TransportResourceId == resource.Id).ToArray();
                for (var period = 1; period <= instance.PlanningHorizon; period++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    foreach (var trip in trips)
                    {
                        if (trip.Lane is not { } lane) continue;
                        var charge = new LinearExpressionBuilder();
                        foreach (var item in characteristics)
                        {
                            var consumption = item.UnitCapacityConsumption?[period] ?? 1;
                            if (consumption <= 0)
                                throw new InvalidOperationException($"La flotte {resource.Id} exige une consommation de capacité positive pour l’article {item.ItemId}, période {period}.");
                            charge.Add(context.GetVariable(FlowKey(resource, lane, item.ItemId, period)), consumption);
                        }
                        charge.Subtract(context.GetVariable(DomainKey(Key(resource, trip.Label, period))), (double)fleet.CapacityPerVehicle);
                        AddConstraint(context, Key(resource, $"load_l{lane.Id}", period), charge.Build(),
                            MathematicalConstraintSense.LessThanOrEqual, 0);
                    }

                    foreach (var site in sites)
                    {
                        var available = new LinearExpressionBuilder();
                        var balance = new LinearExpressionBuilder();
                        var opening = period == 1 ? initial.GetValueOrDefault(site) : 0;
                        if (period > 1)
                        {
                            var previous = context.GetVariable(DomainKey(Key(resource, $"stock_{site}", period - 1)));
                            available.Subtract(previous);
                            balance.Subtract(previous);
                        }
                        foreach (var trip in outbound[site])
                        {
                            var departure = context.GetVariable(DomainKey(Key(resource, trip.Label, period)));
                            available.Add(departure);
                            balance.Add(departure);
                        }
                        foreach (var trip in inbound[site])
                        {
                            if (trip.Duration >= period) continue;
                            var arrival = context.GetVariable(DomainKey(Key(resource, trip.Label, period - trip.Duration)));
                            balance.Subtract(arrival);
                            // Zero-delay trips arrive in this period but cannot finance another departure in it.
                            if (trip.Duration > 0) available.Subtract(arrival);
                        }
                        balance.Add(context.GetVariable(DomainKey(Key(resource, $"stock_{site}", period))));
                        AddConstraint(context, Key(resource, $"balance_{site}", period), balance.Build(),
                            MathematicalConstraintSense.Equal, opening);
                        if (outbound[site].Any())
                            AddConstraint(context, Key(resource, $"available_{site}", period), available.Build(),
                                MathematicalConstraintSense.LessThanOrEqual, opening);
                    }
                }
            }
            return ValueTask.CompletedTask;
        }
    }

    internal sealed class Costs : StandardLotSizingObjectiveTermBuilderBase
    {
        public override string TermFamilyId => "physicalFleetEmptyTripCost";
        public override bool IsEnabled(LotSizingInstance instance, StandardLotSizingFormulationOptions options) => Enabled(instance, options);
        protected override ValueTask BuildTermsAsync(LotSizingInstance instance, MathematicalModelBuildContext context,
            LinearExpressionBuilder expressionBuilder, StandardLotSizingFormulationOptions options, CancellationToken cancellationToken)
        {
            foreach (var resource in instance.SupplyChain.TransportResources)
            {
                if (resource.PhysicalFleet is not { } fleet) continue;
                foreach (var trip in Trips(instance, resource, fleet).Where(trip => trip.Cost > 0))
                for (var period = 1; period <= instance.PlanningHorizon; period++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    AddCostTerm(context, expressionBuilder, DomainKey(Key(resource, trip.Label, period)), (double)trip.Cost);
                }
            }
            return ValueTask.CompletedTask;
        }
    }
}
