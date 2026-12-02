using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The Forge (owner, 2026-12-01): a Mythic City building, unlocked the moment its blueprint is pulled. Part feeding (spare
    /// standard parts → Metal for the Mythic ladder) and the Replicator are its work; they live only here (the Worm and Parts
    /// inventories have no Feed). The slot forging stays on each part's sheet (Features.Forge). Opened from the building in the
    /// City, the Forge unlock and deep links ("forge").
    /// </summary>
    public sealed class ForgeScreen : GearScreen
    {
        public override string Title => "Forge";

        public override string Subtitle =>
            Fmt.Pay(State.Wallet.Get(Currencies.Metal), Currencies.Metal) + "   " + Fmt.Pay(State.Wallet.Get(Currencies.Ore), Currencies.Ore);

        protected override void Build(RectTransform body)
        {
            var def = Content.Blueprint(ContentDb.ForgeId);
            bool open = Session.IsUnlocked(Features.Forge);
            int stars = open ? CitySystem.Stars(State, ContentDb.ForgeId) : 0;
            Part(body, "forge:head", K(open, stars), b => Head(b, def, open, stars));
            if (!open) return;

            var feedable = PartPlanner.Feedable(State, Content, Locks);
            long metal = 0;
            foreach (var p in feedable) metal += PartsSystem.MetalValue(Content, p);
            Part(body, "forge:feed", K(feedable.Count, metal), b => Card(b, "Feed", "Feed spares",
                feedable.Count == 0 ? "No spare standard parts right now. Spares from Parts pulls and boss clears land here."
                    : feedable.Count + " spare standard part" + (feedable.Count == 1 ? "" : "s") + " can become up to +" + Fmt.Pay(metal, Currencies.Metal) + " for the Mythic ladder.",
                "Feed spares", Theme.Warn, OpenFeed, feedable.Count > 0, "OpenFeed"));

            var cfg = Content.PartsConfig;
            int spare = PartPlanner.Candidates(State, Content, null).Count;
            Part(body, "forge:replicator", K(spare, State.Wallet.Get(Currencies.Ore) >= cfg.ReplicateOre), b => Card(b, "Replicator", "Replicator",
                cfg.ReplicateMythics + " spare Mythics + " + Fmt.Pay(cfg.ReplicateOre, Currencies.Ore) + " make 1 copy of a Mythic you own. You have " + spare + " spare Mythic" + (spare == 1 ? "" : "s") + ".",
                "Replicator", Theme.Purple, OpenReplicator, spare >= cfg.ReplicateMythics, "OpenReplicator"));

            Part(body, "forge:slots", "slots", b => Card(b, "Slots", "Forge slots",
                "Forge extra slots into your " + Fmt.Humanize(cfg.ForgeMinRarity.ToString()) + " and better parts from their part sheet.",
                "Open Parts", Theme.Accent, () => App.Open("parts"), false, "OpenParts"));
        }

        private void Head(RectTransform b, BlueprintDef def, bool open, int stars)
        {
            var panel = Ui.RoundPanel(b, Theme.Hex(0x2A1F3D), 28, "ForgeHead");
            var row = Ui.Row(panel.transform, 240, 20, null, 20, "HeadRow");
            Ui.Stretch(row); // the panel has no layout: without this the row kept a new rect's 100 px (one letter per line)
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            Ui.Size((RectTransform)panel.transform, -1, 280, 1, 0);
            var art = Ui.Rect(row, "ForgeArt");
            Ui.Size(art, 220, 220, 0, 0);
            var img = art.gameObject.AddComponent<Image>();
            img.sprite = CityArt.Building(def); img.preserveAspect = true; img.raycastTarget = false;
            var col = Ui.Column(row, 8, 0, null, "HeadText");
            Ui.Size(col, -1, -1, 1, 1);
            Kit.Title(col, "Forge" + (open ? "  " + Fmt.Stars(stars) : ""), 44, Theme.Hex(0xFFB347), TextAnchor.MiddleLeft, "ForgeName");
            Ui.Label(col, open ? def.Description : "Pull the Forge (Mythic blueprint) from a Blueprints pull in the Shop: it unlocks the moment you own it.",
                Theme.FontNormal, Theme.TextDim, TextAnchor.UpperLeft, open ? "ForgeAbout" : "NotOwned");
        }

        private static void Card(RectTransform b, string id, string title, string text, string button, Color color, System.Action onClick, bool badge, string name)
        {
            var panel = Ui.RoundPanel(b, Theme.Hex(0x1E2A44), 24, "Card:" + id);
            Ui.Size((RectTransform)panel.transform, -1, 230, 1, 0);
            var col = Ui.Column(panel.transform, 10, 20, null, "CardBody");
            Ui.Stretch(col);
            Kit.Title(col, title, 38, Color.white, TextAnchor.MiddleLeft, "CardTitle");
            var t = Ui.Label(col, text, Theme.FontNormal, Theme.TextDim, TextAnchor.UpperLeft, "CardText");
            Ui.Size((RectTransform)t.transform, -1, -1, 1, 1);
            var btn = Ui.Button(col, button, onClick, color, 360, 76);
            btn.name = name;
            if (badge) KitV2.Badge((RectTransform)btn.transform, name + "Badge");
        }
    }
}
