using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RogueStars.Client.Editor;
using RogueStars.Client.UiKit;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// The TMP fonts are static atlases (no runtime growth, so the editor never dirties them): every character any UI or content
    /// string uses must already be in the display font, the body font or the symbol fallback.
    /// </summary>
    public sealed class TmpFontCoverageTests
    {
        private static TMP_FontAsset Font(string name) =>
            AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ModularControlsSetup.TmpDir + "/" + name + ".asset");

        [Test]
        public void Fonts_AreStatic()
        {
            foreach (var n in new[] { KitLabel.DisplayFont, KitLabel.BodyFont, KitLabel.SymbolFont })
            {
                var fa = Font(n);
                Assert.That(fa, Is.Not.Null, n);
                Assert.That(fa.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Static), n + " must not grow at runtime");
            }
        }

        [Test]
        public void EveryStringCharacter_HasAGlyph()
        {
            var have = new HashSet<uint>();
            foreach (var n in new[] { KitLabel.DisplayFont, KitLabel.BodyFont, KitLabel.SymbolFont })
                foreach (var c in Font(n).characterTable) have.Add(c.unicode);
            var roots = new[]
            {
                Path.Combine(Application.dataPath, "Scripts"),
                Path.GetFullPath(Path.Combine(Application.dataPath, "../../../shared/RogueStars.Rules/Content")),
            };
            var literal = new Regex("\"((?:[^\"\\\\\\n]|\\\\.)*)\"");
            var missing = new SortedDictionary<char, string>();
            foreach (var root in roots.Where(Directory.Exists))
                foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
                    foreach (Match m in literal.Matches(File.ReadAllText(file)))
                        foreach (var ch in m.Groups[1].Value)
                        {
                            if (ch < 0x20 || char.IsSurrogate(ch) || ch == '\\') continue;
                            if (!have.Contains(ch) && !missing.ContainsKey(ch)) missing[ch] = Path.GetFileName(file);
                        }
            Assert.That(missing, Is.Empty, "no glyph (add to ModularControlsSetup.Prebaked / SymbolsPrebaked and rebuild): "
                + string.Join(", ", missing.Select(kv => "'" + kv.Key + "' U+" + ((int)kv.Key).ToString("X4") + " in " + kv.Value)));
        }
    }
}
