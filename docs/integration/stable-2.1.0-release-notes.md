# LotSizingDataModel 2.1.0

## Physical transport fleets

A transport resource may declare an optional physical fleet. The fleet defines the vehicle count, the capacity per vehicle, the initial allocation by warehouse and the directed empty movements. Each empty movement has its own duration and may have a cost per vehicle. An omitted empty-movement cost is zero. The reverse movement is a separate record, with its own authorisation, duration and cost.

For example, two long-haul trucks may start at Stock Lille and Stock Nantes, one at each site, while sharing the same transport resource. A truck used on one lane is unavailable for another departure until it reaches a warehouse. A directed Hub Centre → Stock Nantes empty movement can have a cost of 12 without changing Stock Nantes → Hub Centre.

The formulation tracks vehicle availability by site and period. A trip with zero duration still consumes one departure for that period. Each article eligible for the fleet resource needs a strictly positive capacity consumption coefficient. Loaded movement duration follows the corresponding assignment lead time. The solution model and checker include the physical-fleet decisions. Instances without a physical fleet continue to use the aggregate transport formulation. Existing supported legacy fleet annotations are migrated when reading a file.

## Production and capacity

- A plant may explicitly declare the items it manufactures. Production routings can record an operation order and whether that order has been confirmed. This order supports scheduling and does not replace the routing lead time used in aggregate planning.
- Resource capacity can distinguish an unbounded period from a closed period. A warehouse-wide limit applies to aggregate storage load independently of the item-specific limit. Additional capacity assigned to an item raises its own limit.
- The CPLEX adapter may reduce unused production setup decisions through a secondary optimisation that preserves the primary objective. This does not introduce a penalty coefficient into the economic objective.

## Upgrading and validation

Use the updated instance model, formulation and checker together when adopting physical fleets. Tools that read an instance should use the current XML reader before relying on the new fleet fields. See the [2.0.1 release notes](stable-2.0.1-release-notes.md) for the prior Xpress fixes.

The validation workflow for this version is [Build-Validated.ps1](../../build/Build-Validated.ps1). The release workflow produces the versioned binaries, documentation and checksums. The [open gaps register](../../governance/STABLE-OPEN-GAPS.json) lists capabilities outside the supported scope.
