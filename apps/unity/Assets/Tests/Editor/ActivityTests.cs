using System.Linq;
using NUnit.Framework;
using Sokak.UI;

namespace Sokak.Tests.Editor
{
    public class ActivityTests
    {
        [Test]
        public void EveryShopItemIsKnown()
        {
            foreach (var s in ActivityUi.Shops)
                foreach (var i in s.items)
                    Assert.IsNotNull(ActivityUi.ItemOf(i), $"{s.id}: {i}");
        }

        [Test]
        public void PricesMatchTheServer()
        {
            Assert.AreEqual(60, ActivityUi.ItemOf("sigara").Value.price);
            Assert.AreEqual(7, ActivityUi.ItemOf("simit").Value.price);
            Assert.AreEqual(30, ActivityUi.ItemOf("olta").Value.price);
            Assert.AreEqual(12, ActivityUi.Menu.First(m => m.id == "kahve").price);
        }

        [Test]
        public void SpotLabelsAndVerbs()
        {
            Assert.AreEqual("Bank", ActivityUi.SpotLabel(0.45));
            Assert.AreEqual("Tabure", ActivityUi.SpotLabel(0.32));
            Assert.AreEqual("Sahil duvarı", ActivityUi.SpotLabel(0.5));
            Assert.AreEqual("Tabureye otur", ActivityUi.SitPrompt(0.32));
            Assert.AreEqual("Sahil duvarına otur", ActivityUi.SitPrompt(0.5));
            Assert.AreEqual("Banka otur", ActivityUi.SitPrompt(0.45));
            Assert.AreEqual("İç", ActivityUi.UseVerb("drink"));
            Assert.AreEqual("Olta at", ActivityUi.UseVerb("fish"));
        }

        [Test]
        public void QuickChatHasTheServersSeventeenLines()
        {
            Assert.AreEqual(17, ChatUi.Phrases.Length);
            Assert.AreEqual("Eyvallah!", ChatUi.Phrases[6]);
            Assert.AreEqual("Bu el bitti sayılır!", ChatUi.Phrases[16]);
            CollectionAssert.AreEqual(new[] { "wave", "laugh", "dance", "point" }, ChatUi.Emotes.Select(e => e.id).ToArray());
        }
    }
}
