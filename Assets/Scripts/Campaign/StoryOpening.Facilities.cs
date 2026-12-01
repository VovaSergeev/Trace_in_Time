using System;
using System.Collections.Generic;
using System.Linq;
using static StoryProgress;

public sealed partial class StoryOpening
{
    static int PrimaryFacility(ShoreState state, Building building) => building switch
    {
        Building.Port => state.portSitePlusOne - 1,
        Building.FisheryWorks => state.fisheryWorksSitePlusOne - 1,
        Building.Mill => state.hasMill ? state.millCell : -1,
        Building.Flax => state.flaxSite - 1,
        Building.LoggingCamp => state.loggingCampSitePlusOne - 1,
        Building.CraftWorkshop => state.craftWorkshopSitePlusOne - 1,
        _ => -1
    };

    static bool IsRepeatableFacility(Building building) =>
        building is Building.Port or Building.FisheryWorks or Building.Mill or Building.Flax or
            Building.LoggingCamp or Building.CraftWorkshop;

    static Building ExtraBuildingAt(ShoreState state, int cell)
    {
        if (state.facilities != null)
            foreach (var site in state.facilities)
                if (site.cell == cell) return (Building)site.kind;
        return Building.None;
    }

    IEnumerable<int> FacilitySites(Building building)
    {
        int first = PrimaryFacility(Shore, building);
        if (first >= 0) yield return first;
        if (Shore.facilities != null)
            foreach (var site in Shore.facilities)
                if (site.kind == (int)building) yield return site.cell;
    }

    bool IsFacility(int cell, Building building) => cell >= 0 &&
        (PrimaryFacility(Shore, building) == cell || ExtraBuildingAt(Shore, cell) == building);

    bool BuildExtraFacility(Building building, int cell)
    {
        if (!Shore.singleTribeLayout || !IsRepeatableFacility(building) || PrimaryFacility(Shore, building) < 0)
            return false;

        Shore.facilities ??= new List<PlacedFacility>();
        Shore.facilities.Add(new PlacedFacility { cell = cell, kind = (int)building });
        DrawExtraFacility(building, cell);
        if (building == Building.LoggingCamp) RefreshLoggingCoverage();
        return true;
    }

    void DrawExtraFacility(Building building, int cell)
    {
        switch (building)
        {
            case Building.Port:
                var pier = CreateCampaignVisual(portModel, "Рыбацкий причал", cell) ??
                    Piece("Рыбацкий причал", cell, UnityEngine.PrimitiveType.Cube, new UnityEngine.Color(.54f,.36f,.22f), .7f,.13f);
                PositionPort(pier, cell, portModel == null);
                break;
            case Building.FisheryWorks: DrawFisheryWorksAt(cell); break;
            case Building.Mill: DrawMill(cell); break;
            case Building.Flax: DrawFlaxYard(cell); break;
            case Building.LoggingCamp: DrawLoggingCamp(cell); break;
            case Building.CraftWorkshop: DrawCraftWorkshop(cell); break;
        }
    }

    int TakeExtraFacility(Building building)
    {
        int index = Shore.facilities?.FindIndex(site => site.kind == (int)building) ?? -1;
        if (index < 0) return -1;
        int cell = Shore.facilities[index].cell;
        Shore.facilities.RemoveAt(index);
        return cell;
    }

    bool ValidExtraFacilities(ShoreState state, Func<int, bool> lot, HashSet<int> queued, HashSet<int> homes)
    {
        if (state.facilities == null || state.facilities.Count == 0) return true;
        if (!state.singleTribeLayout || state.step < ShoreStep.Crew || state.facilities.Count > distance.Count) return false;
        var occupied = new HashSet<int>(homes);
        occupied.UnionWith(queued);
        occupied.UnionWith(state.extraWarehouses ?? Enumerable.Empty<int>());
        occupied.UnionWith(state.planks ?? Enumerable.Empty<int>());
        if (state.quarryFields != null) occupied.UnionWith(state.quarryFields.Select(site => site.cell));
        occupied.Add(state.warehouseSite - 1);
        occupied.Add(state.firstHouseSitePlusOne - 1);
        occupied.Add(state.saplingSite - 1);
        foreach (var building in new[] { Building.Port, Building.FisheryWorks, Building.Mill, Building.Flax, Building.LoggingCamp, Building.CraftWorkshop })
            occupied.Add(PrimaryFacility(state, building));

        return state.facilities.All(site =>
        {
            var building = (Building)site.kind;
            return IsRepeatableFacility(building) && PrimaryFacility(state, building) >= 0 &&
                lot(site.cell) && occupied.Add(site.cell) &&
                (building is not (Building.Port or Building.FisheryWorks) || IsCoast(site.cell));
        });
    }
}
