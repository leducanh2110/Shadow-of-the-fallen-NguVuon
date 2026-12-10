using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace ShadowOfTheFallen.Tests
{
    public sealed class ModeLaunchRequestTests
    {
        private static Type Runtime(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Single(a => a.GetName().Name == "Assembly-CSharp").GetType(name, true);

        [TestCase("Survival")]
        [TestCase("BossRush")]
        public void AdventureArgumentsCannotLaunchOtherModes(string name)
        {
            var mode = Enum.Parse(Runtime("GameModeId"), name);
            object[] args = { mode, 0, null, null };
            Assert.That((bool)Runtime("GameLaunchRequest").GetMethod("TryCreate").Invoke(null, args), Is.False);
        }

        [TestCase(-1)]
        [TestCase(3)]
        public void InvalidAdventureSlotCannotLaunch(int slot)
        {
            object[] args = { Enum.Parse(Runtime("GameModeId"), "Adventure"), slot, null, null };
            Assert.That((bool)Runtime("GameLaunchRequest").GetMethod("TryCreate").Invoke(null, args), Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void AdventurePreservesSlotAndSaveIdentity(int slot)
        {
            var save = Activator.CreateInstance(Runtime("DungeonSave"));
            var type = Runtime("GameLaunchRequest");
            object[] args = { Enum.Parse(Runtime("GameModeId"), "Adventure"), slot, save, null };
            Assert.That((bool)type.GetMethod("TryCreate").Invoke(null, args), Is.True);
            Assert.That(type.GetProperty("AdventureSlot").GetValue(args[3]), Is.EqualTo(slot));
            Assert.That(type.GetProperty("AdventureSave").GetValue(args[3]), Is.SameAs(save));
        }

        [TestCase("katana")][TestCase("reinforced_katana")][TestCase("shadow_blade")]
        [TestCase("greatsword")][TestCase("spear")][TestCase("dual_blades")]
        public void SurvivalLaunchCarriesOnlyWeaponAndSeed(string weapon)
        {
            object[] args={weapon,42,null};var type=Runtime("GameLaunchRequest");
            Assert.That(type.GetMethod("TrySurvival").Invoke(null,args),Is.True);
            Assert.That(type.GetProperty("AdventureSlot").GetValue(args[2]),Is.EqualTo(-1));
            Assert.That(type.GetProperty("AdventureSave").GetValue(args[2]),Is.Null);
            Assert.That(type.GetProperty("StartingWeapon").GetValue(args[2]),Is.EqualTo(weapon));
            Assert.That(type.GetProperty("Seed").GetValue(args[2]),Is.EqualTo(42));
        }
        [Test] public void UnknownSurvivalWeaponCannotLaunch()
        {object[] args={"unknown",42,null};Assert.That(Runtime("GameLaunchRequest").GetMethod("TrySurvival").Invoke(null,args),Is.False);}

        [Test]
        public void UnknownModeCannotLaunch()
        {
            object[] args = { Enum.ToObject(Runtime("GameModeId"), 99), 0, null, null };
            Assert.That((bool)Runtime("GameLaunchRequest").GetMethod("TryCreate").Invoke(null, args), Is.False);
        }
    }
}
