using NUnit.Framework;
using UnityEngine;
using ArknightsPlinko.Editor;

namespace ArknightsPlinko.Tests.EditMode
{
    public class AssemblyBoundaryTests
    {
        [Test]
        public void ApplyProjectSettings_ConfiguresExpectedLayersAndIsolatedPhysicsMatrix()
        {
            ProjectSettingsBootstrapper.ApplyProjectSettings();

            Assert.AreEqual("PlinkoBoardLeft", LayerMask.LayerToName(8));
            Assert.AreEqual("PlinkoBallLeft", LayerMask.LayerToName(9));
            Assert.AreEqual("PlinkoBoardRight", LayerMask.LayerToName(10));
            Assert.AreEqual("PlinkoBallRight", LayerMask.LayerToName(11));
            Assert.AreEqual("BattleBackground", LayerMask.LayerToName(12));
            Assert.AreEqual("BattleUnit", LayerMask.LayerToName(13));
            Assert.AreEqual("BattleVfx", LayerMask.LayerToName(14));

            Assert.IsFalse(Physics2D.GetIgnoreLayerCollision(8, 9), "Left ball must collide with left board.");
            Assert.IsFalse(Physics2D.GetIgnoreLayerCollision(9, 9), "Left balls collide with left balls by default.");
            Assert.IsFalse(Physics2D.GetIgnoreLayerCollision(10, 11), "Right ball must collide with right board.");
            Assert.IsFalse(Physics2D.GetIgnoreLayerCollision(11, 11), "Right balls collide with right balls by default.");

            Assert.IsTrue(Physics2D.GetIgnoreLayerCollision(9, 10), "Left ball must NOT collide with right board.");
            Assert.IsTrue(Physics2D.GetIgnoreLayerCollision(9, 11), "Left ball must NOT collide with right ball.");
            Assert.IsTrue(Physics2D.GetIgnoreLayerCollision(9, 13), "Plinko ball must NOT collide with battle units.");
            Assert.IsTrue(Physics2D.GetIgnoreLayerCollision(13, 13), "Battle units do not collide via Physics2D.");
            Assert.AreEqual(0.02f, Time.fixedDeltaTime, 0.0001f);
        }
    }
}
