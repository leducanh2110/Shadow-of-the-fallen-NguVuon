using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ShadowOfTheFallen.Tests
{
    public sealed class SaveSlotsReleaseTests
    {
        private Type api;
        private Type recordType;
        private IDictionary catalog;
        private string directory;
        private object previousFolder;

        [SetUp]
        public void CreateDisposableSlots()
        {
            // The game uses Unity's predefined runtime assembly, which test assemblies cannot reference directly.
            var runtime = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "Assembly-CSharp");
            api = runtime.GetType("SaveSlots", true);
            recordType = runtime.GetType("DungeonSave", true);
            var itemType = runtime.GetType("ItemDefinition", true);
            catalog = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string), itemType));
            foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/Data/Items" }))
            {
                var item = AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(guid), itemType);
                catalog.Add(itemType.GetProperty("Id").GetValue(item), item);
            }
            directory = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "SaveTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var folder = api.GetProperty("TestFolder");
            previousFolder = folder.GetValue(null);
            folder.SetValue(null, directory);
        }

        [TearDown]
        public void RestoreOriginalFolder()
        {
            api?.GetProperty("TestFolder")?.SetValue(null, previousFolder);
            if (directory == null || !Directory.Exists(directory)) return;
            foreach (string file in Directory.GetFiles(directory)) File.Delete(file);
            Directory.Delete(directory);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void CreatesAndDeletesOnlyTheSelectedSlot(int slot)
        {
            Assert.That(Read(slot, out _), Is.EqualTo("Empty"));
            Assert.That(Write(slot, Record(7), true), Is.True);
            Assert.That(Read(slot, out var record), Is.EqualTo("Ready"));
            Assert.That(Gold(record), Is.EqualTo(7));
            Assert.That(Read((slot + 1) % 3, out _), Is.EqualTo("Empty"));
            Assert.That((bool)api.GetMethod("Delete").Invoke(null, new object[] { slot }), Is.True);
            Assert.That(Read(slot, out _), Is.EqualTo("Empty"));
        }

        [Test]
        public void ARegularCheckpointRetainsAReadableBackup()
        {
            Assert.That(Write(0, Record(11), true), Is.True);
            Assert.That(Write(0, Record(12)), Is.True);
            File.WriteAllText(Primary, "{broken");
            Assert.That(Read(0, out var record), Is.EqualTo("Recovered"));
            Assert.That(Gold(record), Is.EqualTo(11));
        }

        [Test]
        public void StartingOverDoesNotBringBackTheOldRun()
        {
            Assert.That(Write(0, Record(77), true), Is.True);
            Assert.That(Write(0, Record(78)), Is.True);
            Assert.That(File.Exists(Primary + ".bak"), Is.True);
            Assert.That(Write(0, Record(0), true), Is.True);
            Assert.That(File.Exists(Primary + ".bak"), Is.False);
            File.WriteAllText(Primary, "{broken");
            Assert.That(Read(0, out var record), Is.EqualTo("Invalid"));
            Assert.That(record, Is.Null);
        }

        [Test]
        public void FailedWindowsReplacementPutsBackThePreviousBackup()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) Assert.Ignore("Windows file sharing semantics");
            Assert.That(Write(0, Record(77), true), Is.True);
            Assert.That(Write(0, Record(78)), Is.True);
            using (File.Open(Primary, FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.That(Write(0, Record(0), true), Is.False);
            Assert.That(Read(0, out var previous), Is.EqualTo("Ready"));
            Assert.That(Gold(previous), Is.EqualTo(78));
            File.WriteAllText(Primary, "{broken");
            Assert.That(Read(0, out previous), Is.EqualTo("Recovered"));
            Assert.That(Gold(previous), Is.EqualTo(77));
        }

        [TestCase("unknown_item", 1)]
        [TestCase("health_potion", 0)]
        [TestCase("health_potion", -1)]
        [TestCase("health_potion", 100)]
        public void RejectsMalformedInventory(string id, int quantity)
        {
            File.WriteAllText(Primary, Record(0, id, quantity));
            Assert.That(Read(0, out _), Is.EqualTo("Invalid"));
        }

        [TestCase("")]
        [TestCase("\"version\":2,")]
        [TestCase("\"version\":0,")]
        public void RequiresTheSupportedVersionOnDisk(string versionField)
        {
            File.WriteAllText(Primary, Record(0).Replace("\"version\":1,", versionField));
            Assert.That(Read(0, out _), Is.EqualTo("Invalid"));
        }

        [Test]
        public void ExistingVersionOneWithInventoryStillLoads()
        {
            File.WriteAllText(Primary, Record(5, "health_potion", 2));
            Assert.That(Read(0, out var record), Is.EqualTo("Ready"));
            Assert.That(Gold(record), Is.EqualTo(5));
        }

        [TestCase("katana")]
        [TestCase("reinforced_katana")]
        [TestCase("shadow_blade")]
        [TestCase("greatsword")]
        [TestCase("spear")]
        [TestCase("dual_blades")]
        public void EquippedWeaponSurvivesVersionOneRoundTrip(string id)
        {
            string json = Record(7,id,1).Replace("\"weaponSlot\":-1", "\"weaponSlot\":0");
            Assert.That(Write(0,json,true),Is.True);
            Assert.That(Read(0,out var save),Is.EqualTo("Ready"));
            var run=save.GetType().GetField("run").GetValue(save);
            Assert.That((int)run.GetType().GetField("weaponSlot").GetValue(run),Is.Zero);
            var slots=(Array)run.GetType().GetField("slots").GetValue(run);
            var first=slots.GetValue(0);
            Assert.That(first.GetType().GetField("id").GetValue(first),Is.EqualTo(id));
        }

        private string Primary => Path.Combine(directory, "slot-1.json");

        private string Read(int slot, out object record)
        {
            var args = new object[] { slot, catalog, null };
            string result = api.GetMethod("Read").Invoke(null, args).ToString();
            record = args[2];
            return result;
        }

        private bool Write(int slot, string json, bool fresh = false) =>
            (bool)api.GetMethod(fresh ? "WriteNewRun" : "Write").Invoke(
                null, new[] { (object)slot, JsonUtility.FromJson(json, recordType), catalog });

        private static int Gold(object record)
        {
            var run = record.GetType().GetField("run").GetValue(record);
            return (int)run.GetType().GetField("gold").GetValue(run);
        }

        private static string Record(int gold, string item = "", int quantity = 0)
        {
            var slots = string.Join(",", Enumerable.Range(0, 20).Select(index => index == 0
                ? $"{{\"id\":\"{item}\",\"quantity\":{quantity}}}"
                : "{\"id\":\"\",\"quantity\":0}"));
            string run = $"{{\"slots\":[{slots}],\"gold\":{gold},\"hp\":100,\"maximum\":100,\"flags\":0,\"weaponSlot\":-1,\"accessorySlot\":-1}}";
            return "{\"version\":1,\"scene\":\"ForgottenPrison\",\"checkpoint\":\"arrival\"," +
                "\"timestamp\":\"2026-01-01T00:00:00Z\",\"run\":" + run + ",\"entry\":" + run +
                ",\"world\":{\"cleared\":[],\"defeated\":[],\"chests\":[],\"doors\":[],\"ground\":[]}," +
                "\"seconds\":0,\"completed\":false}";
        }
    }
}
