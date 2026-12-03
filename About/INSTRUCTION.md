# Facility lookup for work limits

Manual controls and inventory limits resolve the grower from the current job target once per check. The lookup first uses RimWorld's grower index, then checks the target cell for modded planting buildings before falling back to its growing zone. The result is local to the check, so changes to the map are reflected on the next call.

When choosing a sow job, the inventory rule uses the grower's selected crop. An active sow job uses the crop it was assigned, and harvest checks use the target plant's definition. The map's stock check still runs every 600 ticks.
