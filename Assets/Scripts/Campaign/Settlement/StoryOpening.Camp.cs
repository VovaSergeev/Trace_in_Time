using System;
using System.Linq;
using UnityEngine;
using static StoryProgress;

public sealed partial class StoryOpening
{
    private int[] clearing;
    private GameObject preview;

    private void LocateClearing()
    {
        var candidates = distance.Keys.Where(c => c != beach && c != keeper && c != platform &&
            c != grove && !bushes.Contains(c)).ToList();
        var first = candidates.OrderBy(c => world.GetTile(c % world.Width, c / world.Width).type == HexTileType.Grass ? 0 : 1)
            .ThenBy(c => distance[c]).ThenBy(c => c).First();
        clearing = candidates.OrderBy(c => (world.CellPosition(c) - world.CellPosition(first)).sqrMagnitude)
            .ThenBy(c => c).Take(3).ToArray();
    }

    private bool ValidCamp(StoryProgress p)
    {
        bool valid(Method m, int cell) => m == Method.None ? cell == -1 :
            (m == Method.Local || m == Method.Future) && clearing.Contains(cell);
        return valid(p.camp,p.campCell) && valid(p.shop,p.shopCell) && p.boards >= 0 &&
            p.trace >= 0 && p.trace <= TraceLimit && (p.camp == Method.None || p.stage >= 3) &&
            (p.shop == Method.None || (p.camp != Method.None && p.campCell != p.shopCell));
    }

    private void RestoreCamp()
    {
        if (progress.camp != Method.None) PlaceBuilding(false,progress.campCell);
        if (progress.shop != Method.None) PlaceBuilding(true,progress.shopCell);
    }

    private GameObject PlaceBuilding(bool shop,int cell,bool ghost = false)
    {
        var building = CreateCampaignBuilding(shop ? workshopModel : campModel, shop ? 1 : 0,
            shop ? "Мастерская" : "Лагерь", cell, ghost);
        if (building != null) building.name = ghost ? "Эскиз" : shop ? "Мастерская" : "Лагерь";
        return building;
    }

    private void RemovePreview()
    {
        HideLoggingRadius();
        if (preview == null) return;
        preview.SetActive(false);
        Destroy(preview);
        preview = null;
        previewUsesPrefab = false;
    }

    private void CampMenu()
    {
        modal = true;
        bool built = progress.shop != Method.None;
        bool shop = progress.camp != Method.None;
        var page = Dialogues.Get("camp.choose");
        panel.Show(page.title, built ? page.Answer("built")
            : StoryDialogueData.Fill(page.text, ("target", page.Answer(shop ? "workshop" : "camp"))), true);
        if (built) panel.Action(page.Answer("go"), () => OpenSite(progress.shopCell));
        else
        {
            for (int i = 0; i < clearing.Length; i++)
            {
                int cell = clearing[i];
                if (cell != progress.campCell) panel.Action(StoryDialogueData.Fill(page.Answer("lot"), ("number", i + 1)), () => OpenSite(cell));
            }
        }
        panel.Action(page.Answer("back"),Hud);
    }

    private void VisitLot(int cell)
    {
        if (cell == progress.shopCell) { Workshop(); return; }
        if (cell == progress.campCell || progress.shop != Method.None) { CampMenu(); return; }
        modal = true;
        bool shop = progress.camp != Method.None;
        int futureTrace = shop ? Campaign.WorkshopFutureTrace : Campaign.CampFutureTrace;
        RemovePreview();
        preview = PlaceBuilding(shop,cell,true);
        var page = Dialogues.Get("camp.place");
        panel.Show(page.Answer(shop ? "shopTitle" : "campTitle"),
            StoryDialogueData.Fill(page.text, ("wood", progress.wood), ("hours", progress.hours)),false);
        Option(page.Answer("local"),Balance.CampAndWorkshopLogs,Balance.LocalConstructionHours,0, () => Construct(Method.Local));
        Option(page.Answer("future"),Balance.CampAndWorkshopLogs,Balance.FutureConstructionHours,futureTrace, () => Construct(Method.Future));
        panel.Action(page.Answer("cancel"), () => { RemovePreview(); Hud(); });

        bool Construct(Method method)
        {
            if (preview == null || (shop ? progress.shop : progress.camp) != Method.None) return false;
            if (PlaceBuilding(shop,cell) == null) return false;
            RemovePreview();
            if (shop) { progress.shop = method; progress.shopCell = cell; }
            else { progress.camp = method; progress.campCell = cell; }
            return true;
        }
    }

    private void Workshop()
    {
        modal = true;
        bool local = progress.shop == Method.Local;
        var page = Dialogues.Get("camp.workshop");
        panel.Show(page.title, StoryDialogueData.Fill(page.text,
            ("method", page.Answer(local ? "local" : "future")), ("wood", progress.wood),
            ("boards", progress.boards), ("hours", progress.hours)), true);
        for (int batches = 1; batches <= 2; batches++)
        {
            int amount = batches * Balance.WorkshopBoardOutput;
            Option(StoryDialogueData.Fill(page.Answer(batches == 1 ? "one" : "many"), ("amount", amount)), batches * (local ? Balance.LocalWorkshopInput : Balance.FutureWorkshopInput), batches * (local ? Balance.LocalWorkshopHours : Balance.FutureWorkshopHours),0,
                () => { progress.boards += amount; return true; });
        }
        if (local) Option(page.Answer("refit"),Balance.WorkshopRefitLogs,Balance.WorkshopRefitHours,Campaign.WorkshopFutureTrace, () => { if (progress.shop != Method.Local) return false; progress.shop = Method.Future; return true; });
        panel.Action(page.Answer("back"), Hud);
    }

    private void Option(string label,int wood,int hours,int trace,Func<bool> apply)
    {
        int day = progress.day;
        var page = Dialogues.Get("camp.offer");
        string traceText = trace > 0 ? StoryDialogueData.Fill(page.Answer("trace"), ("trace", trace)) : "";
        string price = StoryDialogueData.Fill(page.Answer("price"), ("wood", wood), ("hours", hours), ("trace", traceText));
        string missing = progress.wood < wood ? page.Answer("woodMissing") : progress.hours < hours ? page.Answer("timeMissing") : "";
        var button = panel.Action(StoryDialogueData.Fill(page.text, ("label", label), ("price", price), ("missing", missing)), () =>
        {
            if (!modal || day != progress.day || progress.hours < hours || progress.wood < wood) return;
            if (!apply()) return;
            progress.wood -= wood;
            progress.hours -= hours;
            progress.trace = Mathf.Min(TraceLimit,progress.trace + trace);
            FinishWork();
        });
        button.interactable = missing.Length == 0;
    }
}
