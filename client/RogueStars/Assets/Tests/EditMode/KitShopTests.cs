using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>Kit v3 showpieces batch 2: the Diamond ladder, the Diamond-priced offers with the purchase dialog, the item cards.</summary>
    public sealed class KitShopTests
    {
        private AppFixture _f;

        [SetUp] public void SetUp() => _f = new AppFixture();
        [TearDown] public void TearDown() => _f.Dispose();

        private GameState S => _f.Service.State;
        private ContentDb C => _f.Service.Content;

        private ShopScreen Open(int tab)
        {
            S.Onboarding.Unlocked[Features.Parts] = _f.Service.NowMs;
            var shop = new ShopScreen(tab);
            _f.App.Router.Push(shop);
            return shop;
        }

        private static T Named<T>(Transform root, string name) where T : Component =>
            root.GetComponentsInChildren<T>(true).FirstOrDefault(c => c.name == name);

        private static string SpriteName(Transform root, string name) => Named<Image>(root, name)?.sprite?.name;

        [Test]
        public void DiamondsTab_IsAnEscalatingLadder_WithBonusAndBestValue()
        {
            var shop = Open(1);
            var root = shop.Root.transform;
            Assert.That(Named<RectTransform>(root, "Section:DiamondPack"), Is.Not.Null);
            Assert.That(Named<RectTransform>(root, "BonusBanner"), Is.Not.Null, "the first-purchase bonus told once");
            var packs = C.Products.Values.Where(p => p.Kind == ProductKind.DiamondPack).OrderBy(p => p.PriceUsdCents).ToList();
            Assert.That(packs.Count, Is.EqualTo(6));
            for (int i = 0; i < packs.Count; i++)
            {
                var card = Named<RectTransform>(root, "Offer:" + packs[i].Id);
                Assert.That(card, Is.Not.Null, packs[i].Id);
                Assert.That(card.GetComponent<Image>().sprite.name, Is.EqualTo("product_frame_" + KitShop.LadderFrames[i]), packs[i].Id);
                Assert.That(SpriteName(card, "PackArt"), Is.EqualTo(KitShop.Ladder[i]), packs[i].Id);
                Assert.That(Named<RectTransform>(card, "BonusBadge"), Is.Not.Null, "first purchase still open");
            }
            Assert.That(ShopScreen.BestValue(packs).Id, Is.EqualTo("diamonds_8000"));
            Assert.That(Named<RectTransform>(root, "Offer:diamonds_8000").Find("BestValueBadge"), Is.Not.Null);
            Assert.That(root.GetComponentsInChildren<RectTransform>(true).Count(t => t.name == "BestValueBadge"), Is.EqualTo(1));
            // real money only on the green price button (or Soon while the store does not offer the pack)
            var buy = Named<Button>(root, "Buy:diamonds_60") ?? Named<Button>(root, "ComingSoon:diamonds_60");
            Assert.That(buy, Is.Not.Null);
        }

        [Test]
        public void OffersTab_DiamondPrice_ConfirmsOnThePurchaseDialog()
        {
            var shop = Open(ShopScreen.OffersTab);
            var p = C.Product("starter_worm");
            Assert.That(ShopSystem.IsDiamondPriced(p), Is.True);
            Assert.That(Named<RectTransform>(shop.Root.transform, "Offer:" + p.Id).GetComponent<Image>().sprite.name, Is.EqualTo("premium_panel"));
            var price = Named<Button>(shop.Root.transform, "BuyOffer:" + p.Id);
            Assert.That(price, Is.Not.Null);
            Assert.That(price.interactable, Is.EqualTo(S.Wallet.Get(Currencies.Diamonds) >= p.PriceDiamonds));
            Assert.That(Named<Button>(shop.Root.transform, "Buy:" + p.Id), Is.Null, "no real-money button for a bundle");

            S.Wallet.Add(Currencies.Diamonds, p.PriceDiamonds);
            long before = S.Wallet.Get(Currencies.Diamonds);
            var modal = shop.ConfirmOffer(p);
            Assert.That(modal.Root.name, Is.EqualTo("Modal:Purchase"));
            Assert.That(Named<Image>(modal.Root.transform, "Box").sprite.name, Is.EqualTo("purchase_dialog"));
            Named<Button>(modal.Root.transform, "Cancel").onClick.Invoke();
            Assert.That(modal.IsOpen, Is.False);
            Assert.That(ShopSystem.PurchaseCount(S, p.Id), Is.EqualTo(0));

            modal = shop.ConfirmOffer(p);
            Named<Button>(modal.Root.transform, "Confirm").onClick.Invoke();
            Assert.That(ShopSystem.PurchaseCount(_f.Service.State, p.Id), Is.EqualTo(1));
            Assert.That(_f.Service.State.Wallet.Get(Currencies.Diamonds), Is.EqualTo(before - p.PriceDiamonds + 300));
        }

        [Test]
        public void ItemsTab_ItemsAreFramedCards_WithDiamondPrices()
        {
            var shop = Open(3);
            var it = C.ShopItem("daily_part_tokens");
            var card = Named<RectTransform>(shop.Root.transform, "Item:" + it.Id);
            Assert.That(card, Is.Not.Null);
            Assert.That(card.GetComponent<Image>().sprite.name, Does.StartWith("product_frame_"));
            var b = Named<Button>(card, "Buy:" + it.Id);
            Assert.That(b.GetComponent<Image>().sprite.name, Is.EqualTo("price_button_blue"));
        }
    }
}
