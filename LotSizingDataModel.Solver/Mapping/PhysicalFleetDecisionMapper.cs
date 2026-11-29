using LotSizingDataModel.Solution;
using LotSizingDataModel.Solver.Execution;

namespace LotSizingDataModel.Solver.Mapping;

internal sealed class PhysicalFleetDecisionMapper : MathematicalDecisionMapperBase
{
    public override string Category => MathematicalDecisionCategory.PhysicalFleet;

    protected override void MapValue(MathematicalSolutionMappingContext context, LotSizingSolution solution,
        MathematicalDomainKey domainKey, MathematicalVariableValue variableValue)
    {
        solution.PhysicalFleetDecisions.Add(new()
        {
            DomainKey = domainKey.ToString(),
            VehicleCount = checked((int)Math.Round(variableValue.Value))
        });
    }
}
