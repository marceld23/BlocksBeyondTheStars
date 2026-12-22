// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4285–#4288: the player's own figure in the Inventory's detail column, guarded as source text (the Unity scripts cannot
/// load headless — the <see cref="WalletUiWiringTests"/> pattern): the figure replaces the second copy of the page bar, it
/// wears the worn gear while the Me tab's does not, the Suit page keeps it above a picked piece, the preview gets every
/// painting, and the light devices draw it less often.
/// </summary>
public sealed class InventoryFigureWiringTests
{
    private static string Parts(string type) => ClientTestPaths.ScriptPartsText(type);

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void TheInventoryOverview_IsTheFigureBesideTheStatusRows_NotASecondPageBar()
    {
        string pages = Script("CraftingTechShipUI.InventoryPages.cs");
        Assert.Contains("float y = AddInventoryFigure(0f);", pages);
        Assert.DoesNotContain("AddOverviewRow", pages); // the old rows were buttons onto the pages the bar above opens
        Assert.DoesNotContain("AddButton(_detail", pages);
        Assert.Contains("float statusBottom = AddInventoryStatus(StatusColX, y, StatusColW);", Script("CraftingTechShipUI.InventoryFigure.cs"));
    }

    [Fact]
    public void ThePreviewRig_RendersOnTheInventory_AndStaysTheOnlyRigOnScreen()
    {
        string menu = Parts("CraftingTechShipUI");
        Assert.Contains("bool showAvatar = _mode == Mode.Character || ShowsInventoryFigure;", menu);
        Assert.Contains("bool showShip = _mode == Mode.Ship && _category == \"paint\";", menu); // B53: never both at once
        Assert.Contains("_avatarPreview.SetActive(true);", Script("CraftingTechShipUI.InventoryFigure.cs"));
    }

    [Fact]
    public void TheInventoryFigure_WearsTheGear_TheMeTabShowsTheSkinAlone()
    {
        string figure = Script("CraftingTechShipUI.InventoryFigure.cs");
        Assert.Contains("SyncAvatarPreview(wearGear: true);", figure);
        Assert.Contains("_avatarPreview.SetGear(wearGear && Game != null ? GearLook.Mask(Game.Wears) : 0);", figure);

        string me = Script("CraftingTechShipUI.Character.cs");
        Assert.Contains("SyncAvatarPreview(wearGear: false);", me);
        Assert.DoesNotContain("wearGear: true", me);

        Assert.Contains("public void SetGear(int mask) => _avatar?.SetGear(mask);", Script("AvatarPreviewRig.cs"));
    }

    [Fact]
    public void TheSuitPage_KeepsTheFigure_AbovePickedPiecesDetails()
    {
        string menu = Parts("CraftingTechShipUI");
        Assert.Contains(
            "private bool ShowsInventoryFigure => _mode == Mode.Inventory && _category != \"body\" && (string.IsNullOrEmpty(_selected) || _category == \"suit\");",
            menu);
        Assert.Contains("DetailInventory(ShowsInventoryFigure ? AddInventoryFigure(0f) + 16f : 0f)", menu);
        Assert.Contains("private float DetailInventory(float top)", menu);
    }

    [Fact]
    public void ThePreview_GetsEveryPainting_WheneverItIsShown()
    {
        string figure = Script("CraftingTechShipUI.InventoryFigure.cs");
        Assert.Contains("_avatarPreview.SetBodyPaint(part, s.GetBodyPaint(part));", figure);
        Assert.Contains("_avatarPreview.SetFace(s.FacePixels);", figure);

        // #4288: the Me tab's preview goes through the same routine — before, only the list's rebuild put the paintings on.
        string me = Script("CraftingTechShipUI.Character.cs");
        int preview = me.IndexOf("private float BuildCharacterPreview()", StringComparison.Ordinal);
        Assert.True(preview > 0, "BuildCharacterPreview not found");
        Assert.Contains("SyncAvatarPreview(wearGear: false);", me.Substring(preview, 400));
    }

    [Fact]
    public void PotatoAndTheBrowser_DrawThePreviewLessOften()
    {
        string figure = Script("CraftingTechShipUI.InventoryFigure.cs");
        Assert.Contains("ClientSettings.FarViewLightDevice || FxKit.Preset == QualityPreset.Potato", figure);
        Assert.Contains("_avatarPreview.RenderEvery = LightAvatarPreview ? 3 : 1;", figure);
        Assert.Contains("_cam.enabled = RenderEvery <= 1 || Time.frameCount % RenderEvery == 0;", Script("AvatarPreviewRig.cs"));
    }
}
