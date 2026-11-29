using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// Segmented frames (KitSegmentedFrame, docs/design/ui-kit-v3.md "Segmented frames") and THE rarity look table (KitRarity):
    /// the segments cover the imported files, lay out to exactly the rect, fixed cells keep their pixel aspect at every aspect
    /// ratio, and every rarity is drawn in one colour everywhere (Legendary purple).
    /// </summary>
    public sealed class KitSegmentedFrameTests
    {
        private static readonly Vector2[] Rects =
        {
            new Vector2(1000, 246), new Vector2(560, 280), new Vector2(260, 416), new Vector2(940, 700), new Vector2(160, 160), new Vector2(140, 44),
        };

        [Test]
        public void Segments_CoverTheImportedFile_AndEveryBandStretches()
        {
            Assert.That(KitSegmentedFrame.Table.Length, Is.EqualTo(14));
            foreach (var g in KitSegmentedFrame.Table)
            {
                var s = Kit3Art.Get(g.Id);
                Assert.That(s, Is.Not.Null, g.Id);
                Assert.That(s.rect.size, Is.EqualTo(g.RefSize), g.Id + ": measured on the imported file (re-run tools/art/kit3/segments.py after a remaster)");
                Assert.That(g.Y.Sum(x => x.Len), Is.EqualTo(g.RefSize.y), g.Id + " y");
                Assert.That(g.X.Length, Is.EqualTo(g.Y.Length), g.Id + ": an x segmentation per y segment");
                Assert.That(g.Y.Any(x => x.Stretch), Is.True, g.Id + " stretches in y");
                foreach (var band in g.X)
                {
                    Assert.That(band.Sum(x => x.Len), Is.EqualTo(g.RefSize.x), g.Id + " x");
                    Assert.That(band.Any(x => x.Stretch), Is.True, g.Id + " every band stretches in x");
                }
                Assert.That(KitSegmentedFrame.Of(g.Id), Is.SameAs(g));
            }
        }

        [Test]
        public void Layout_SumsToTheRect_FixedCellsKeepTheirAspect()
        {
            foreach (var g in KitSegmentedFrame.Table)
            {
                var p = Kit3Art.Piece(g.Id);
                foreach (var r in Rects)
                {
                    float m = KitSegmentedFrame.Multiplier(p, g, g.RefSize, r);
                    var ey = KitSegmentedFrame.Layout(g.Y, 1, r.y, m);
                    Edges(ey, r.y, g.Id + " y " + r);
                    foreach (var band in g.X)
                    {
                        var ex = KitSegmentedFrame.Layout(band, 1, r.x, m);
                        Edges(ex, r.x, g.Id + " x " + r);
                        for (int i = 0; i < band.Length; i++)
                            if (!band[i].Stretch) Assert.That(ex[i + 1] - ex[i], Is.EqualTo(band[i].Len / m).Within(1e-3f), g.Id + " fixed x");
                    }
                    for (int j = 0; j < g.Y.Length; j++)
                        if (!g.Y[j].Stretch) Assert.That(ey[j + 1] - ey[j], Is.EqualTo(g.Y[j].Len / m).Within(1e-3f), g.Id + " fixed y");
                }
            }
        }

        private static void Edges(float[] e, float size, string what)
        {
            Assert.That(e[0], Is.EqualTo(0), what);
            Assert.That(e[e.Length - 1], Is.EqualTo(size).Within(1e-3f), what + ": the frame closes on the rect");
            for (int i = 1; i < e.Length; i++) Assert.That(e[i], Is.GreaterThanOrEqualTo(e[i - 1] - 1e-4f), what + ": no overlap");
        }

        [Test]
        public void Multiplier_ScalesWithTheFile_ForHighResRemasters()
        {
            foreach (var g in KitSegmentedFrame.Table)
            {
                var p = Kit3Art.Piece(g.Id);
                var r = new Vector2(1000, 246);
                Assert.That(KitSegmentedFrame.Multiplier(p, g, g.RefSize * 2, r), Is.EqualTo(2 * KitSegmentedFrame.Multiplier(p, g, g.RefSize, r)).Within(1e-3f), g.Id);
            }
        }

        [Test]
        public void AppliedFrame_DrawsTheGrid_OrnamentsUnsquashed_NoGaps()
        {
            var host = new GameObject("Host", typeof(RectTransform));
            try
            {
                foreach (var g in KitSegmentedFrame.Table)
                    foreach (var r in new[] { new Vector2(1000, 246), new Vector2(260, 416) })
                    {
                        var go = new GameObject(g.Id, typeof(RectTransform), typeof(Image));
                        go.transform.SetParent(host.transform, false);
                        var rt = (RectTransform)go.transform;
                        rt.sizeDelta = r;
                        var img = go.GetComponent<Image>();
                        Assert.That(Kit3Art.Apply(img, Kit3Art.Get(g.Id)), Is.True, g.Id);
                        var seg = go.GetComponent<KitSegmentedFrame>();
                        Assert.That(seg != null && seg.enabled, Is.True, g.Id + " segmented");
                        Assert.That(img.type, Is.EqualTo(Image.Type.Sliced), g.Id + ": layouts keep the 9-slice preferred size, only the mesh is the grid");
                        var verts = Mesh(img, seg);
                        Assert.That(verts.Count, Is.LessThanOrEqualTo(4 * g.X.Sum(b => b.Length)).And.GreaterThan(0), g.Id + " one quad per cell (a connector squeezed to 0 is left out)");
                        var tex = img.sprite.texture;
                        float area = 0;
                        for (int q = 0; q < verts.Count; q += 4)
                        {
                            Vector3 a = verts[q].position, c = verts[q + 2].position;
                            Vector2 ua = verts[q].uv0, uc = verts[q + 2].uv0;
                            float w = c.x - a.x, h = c.y - a.y, pw = (uc.x - ua.x) * tex.width, ph = (uc.y - ua.y) * tex.height;
                            area += w * h;
                            Assert.That(w > 0 && h > 0, Is.True, g.Id);
                            // the corner cells keep the art's pixel aspect (one scale for both axes)
                            if (q == 0) Assert.That(w / h, Is.EqualTo(pw / ph).Within(0.02f * pw / ph), g.Id + " corner aspect at " + r);
                        }
                        var rect = rt.rect;
                        Assert.That(area, Is.EqualTo(rect.width * rect.height).Within(rect.width * rect.height * 1e-4f), g.Id + ": the cells tile the rect, no gap");
                        Assert.That(verts.Min(v => v.position.x), Is.EqualTo(rect.xMin).Within(1e-3f));
                        Assert.That(verts.Max(v => v.position.x), Is.EqualTo(rect.xMax).Within(1e-3f));
                        Assert.That(verts.Min(v => v.position.y), Is.EqualTo(rect.yMin).Within(1e-3f));
                        Assert.That(verts.Max(v => v.position.y), Is.EqualTo(rect.yMax).Within(1e-3f));
                        var ins = KitSegmentedFrame.Insets(img);
                        Assert.That(ins.x + ins.z < rect.width && ins.y + ins.w < rect.height, Is.True, g.Id + " the face is inside the frame");
                    }
                // a non-frame sprite on the same image turns the grid off
                var any = host.transform.GetChild(0).GetComponent<Image>();
                Kit3Art.Apply(any, Kit3Art.Get(Kit3Art.Panels + "panel_hologram"));
                Assert.That(any.GetComponent<KitSegmentedFrame>().enabled, Is.False);
            }
            finally { Object.DestroyImmediate(host); }
        }

        private static List<UIVertex> Mesh(Image img, KitSegmentedFrame seg)
        {
            var vh = new VertexHelper();
            vh.AddVert(Vector3.zero, Color.white, Vector2.zero); // Image's own quad, replaced
            seg.ModifyMesh(vh);
            var list = new List<UIVertex>();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                var v = new UIVertex();
                vh.PopulateUIVertex(ref v, i);
                list.Add(v);
            }
            vh.Dispose();
            return list;
        }

        // ---- THE rarity table ----------------------------------------------------------------------------------------

        [Test]
        public void RarityTable_LegendaryIsPurpleEverywhere_MythicRed_SignatureGold()
        {
            var leg = KitRarity.Legendary;
            Assert.That(leg.Colour, Is.EqualTo("purple"));
            Assert.That(KitRun.CardFrame("Legendary"), Is.EqualTo(Kit3Art.Panels + "frame_portal"));
            Assert.That(KitRun.CardRibbon("Legendary"), Is.EqualTo("purple"));
            Assert.That(KitRun.CardTint("Legendary"), Is.EqualTo(Color.white));
            Assert.That(KitV2.RarityFrameV3(3), Is.EqualTo(Kit3Art.Shop + "product_frame_purple"));
            Assert.That(KitReveal.Tier(3), Is.EqualTo("epic"), "the kit's purple 04 set");
            Assert.That(KitReveal.BurstId(3), Does.EndWith("burst_purple"));

            var my = KitRarity.Mythic;
            Assert.That(my.Ribbon, Is.EqualTo("red"));
            Assert.That(my.Tint.r, Is.GreaterThan(2 * my.Tint.g), "Mythic frames are tinted red");
            Assert.That(KitV2.RarityTintV3(4), Is.EqualTo(my.Tint));
            Assert.That(KitReveal.Tier(4), Is.EqualTo("mythic"));

            var sig = KitRarity.Signature;
            Assert.That(sig.Colour, Is.EqualTo("gold"));
            Assert.That(sig.CardFrame, Is.Not.EqualTo(leg.CardFrame).And.Not.EqualTo(my.CardFrame));
            Assert.That(sig.Ribbon, Is.Not.EqualTo(leg.Ribbon).And.Not.EqualTo(my.Ribbon));

            // every rarity its own colour, ribbon and card frame; game rarity i reads the same look in all three places
            var rar = KitRarity.ByRarity.Concat(new[] { sig }).ToList();
            Assert.That(rar.Select(l => l.Colour).Distinct().Count(), Is.EqualTo(rar.Count));
            Assert.That(rar.Select(l => l.Ribbon).Distinct().Count(), Is.EqualTo(rar.Count));
            Assert.That(rar.Select(l => l.CardFrame + l.Tint).Distinct().Count(), Is.EqualTo(rar.Count));
            for (int i = 0; i < 5; i++)
            {
                var l = KitRarity.Of(i);
                Assert.That(KitV2.RarityFrameV3(i), Is.EqualTo(l.TileFrame));
                Assert.That(KitReveal.Tier(i), Is.EqualTo(l.Reveal));
                Assert.That(KitReveal.BurstId(i), Is.EqualTo(l.Burst));
                Assert.That(KitRun.CardFrame(l.Name), Is.EqualTo(l.CardFrame));
                Assert.That(KitRun.CardRibbon(l.Name), Is.EqualTo(l.Ribbon));
            }
            foreach (var l in KitRarity.All)
                foreach (var id in new[] { l.CardFrame, l.TileFrame, Kit3Art.Banners + "ribbon_" + l.Ribbon, l.Burst, Kit3Art.Rewards + "pedestal_" + l.Reveal })
                    Assert.That(Kit3Art.Get(id), Is.Not.Null, l.Name + ": " + id);
            foreach (var l in KitRarity.All)
            {
                Assert.That(KitSegmentedFrame.Of(l.CardFrame), Is.Not.Null, l.Name + ": the card frame is segmented (never stretched)");
                Assert.That(KitSegmentedFrame.Of(l.TileFrame), Is.Not.Null, l.Name + ": the tile frame is segmented");
            }
        }
    }
}
