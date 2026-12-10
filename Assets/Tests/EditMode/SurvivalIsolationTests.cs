using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace ShadowOfTheFallen.Tests
{
    public sealed class SurvivalIsolationTests
    {
        static Type T(string n)=>AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name=="Assembly-CSharp").GetType(n,true);
        string directory;object oldSave,oldRecords;
        [SetUp] public void Setup()
        {
            T("RunContext").GetMethod("Clear").Invoke(null,null);
            directory=Path.GetFullPath("Temp/SurvivalTests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            oldSave=T("SaveSlots").GetProperty("TestFolder").GetValue(null);oldRecords=T("SurvivalRecords").GetProperty("TestFolder").GetValue(null);
            T("SaveSlots").GetProperty("TestFolder").SetValue(null,directory);T("SurvivalRecords").GetProperty("TestFolder").SetValue(null,Path.Combine(directory,"Records"));
        }
        [TearDown]public void Finish()
        {
            T("RunContext").GetMethod("Clear").Invoke(null,null);T("SaveSlots").GetProperty("TestFolder").SetValue(null,oldSave);T("SurvivalRecords").GetProperty("TestFolder").SetValue(null,oldRecords);
            if(Directory.Exists(directory))Directory.Delete(directory,true);
        }
        object Context()=>T("RunContext").GetMethod("Survival").Invoke(null,new object[]{"katana",7});
        [Test]public void FreshContextCannotCarryAdventureState()
        {
            var a=Context();var b=Context();Assert.That(T("RunContext").GetProperty("AdventureSlot").GetValue(a),Is.EqualTo(-1));Assert.That(T("RunContext").GetProperty("AdventureSave").GetValue(a),Is.Null);
            Assert.That(T("RunContext").GetProperty("RunId").GetValue(a),Is.Not.EqualTo(T("RunContext").GetProperty("RunId").GetValue(b)));
        }
        [Test]public void QueuedAndConsumedSurvivalBlockEverySlotEntryPoint()
        {
            string primary=Path.Combine(directory,"slot-1.json");File.WriteAllText(primary,"sentinel bytes");
            var api=T("RunContext");api.GetMethod("Queue").Invoke(null,new[]{Context()});
            for(int state=0;state<2;state++)
            {
                Assert.That(api.GetProperty("AdventureAllowed").GetValue(null),Is.False);
                Assert.That(T("SaveSlots").GetMethod("Delete").Invoke(null,new object[]{0}),Is.False);
                object[] read={0,null,null};Assert.That(T("SaveSlots").GetMethod("Read").Invoke(null,read).ToString(),Is.EqualTo("Invalid"));
                foreach(string write in new[]{"Write","WriteNewRun"})Assert.That(T("SaveSlots").GetMethod(write).Invoke(null,new object[]{0,null,null}),Is.False);
                Assert.That(File.ReadAllText(primary),Is.EqualTo("sentinel bytes"));api.GetMethod("Consume").Invoke(null,null);
            }
            api.GetMethod("Clear").Invoke(null,null);Assert.That(api.GetProperty("AdventureAllowed").GetValue(null),Is.True);
        }
        object Record(int score,int wave,float seconds=20)=>JsonUtility.FromJson("{\"runId\":\"test\",\"weapon\":\"spear\",\"timestamp\":\"2026-12-09T00:00:00Z\",\"score\":"+score+",\"completedWave\":"+wave+",\"defeated\":5,\"seconds\":"+seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)+"}",T("SurvivalRecord"));
        [Test]public void RecordsRoundTripAndKeepSeparateBestWave()
        {
            object[] args={Record(100,2),null};Assert.That(T("SurvivalRecords").GetMethod("Submit").Invoke(null,args),Is.True);
            args=new object[]{Record(80,3),null};Assert.That(T("SurvivalRecords").GetMethod("Submit").Invoke(null,args),Is.True);
            object[] read={null};Assert.That(T("SurvivalRecords").GetMethod("Read").Invoke(null,read).ToString(),Is.EqualTo("Ready"));
            var data=read[0];Assert.That(T("SurvivalRecord").GetField("score").GetValue(data.GetType().GetField("bestScore").GetValue(data)),Is.EqualTo(100));
            Assert.That(T("SurvivalRecord").GetField("completedWave").GetValue(data.GetType().GetField("bestWave").GetValue(data)),Is.EqualTo(3));
        }
        [Test]public void CorruptPrimaryRecoversBackupAndBothCorruptBecomeEmptyData()
        {
            object[] args={Record(100,2),null};T("SurvivalRecords").GetMethod("Submit").Invoke(null,args);args=new object[]{Record(200,3),null};T("SurvivalRecords").GetMethod("Submit").Invoke(null,args);
            string file=(string)T("SurvivalRecords").GetProperty("FilePath").GetValue(null);File.WriteAllText(file,"broken");object[] read={null};Assert.That(T("SurvivalRecords").GetMethod("Read").Invoke(null,read).ToString(),Is.EqualTo("Recovered"));
            File.WriteAllText(file+".bak","broken");Assert.That(T("SurvivalRecords").GetMethod("Read").Invoke(null,read).ToString(),Is.EqualTo("Corrupt"));
            Assert.That(read[0].GetType().GetField("bestScore").GetValue(read[0]),Is.Null);
        }
        [Test]public void RecordComparisonUsesExplicitTieBreaks()
        {
            Assert.That(T("SurvivalRecords").GetMethod("Compare").Invoke(null,new[]{Record(100,2,10),Record(100,2,20),(object)false}),Is.EqualTo(1));
            Assert.That(T("SurvivalRecords").GetMethod("Compare").Invoke(null,new[]{Record(100,2),Record(100,2),(object)false}),Is.EqualTo(0));
        }

        [TestCase("version")][TestCase("ruleset")]
        public void MissingRecordSchemaIsRejected(string field)
        {
            object[] args={Record(100,2),null};T("SurvivalRecords").GetMethod("Submit").Invoke(null,args);
            string file=(string)T("SurvivalRecords").GetProperty("FilePath").GetValue(null);
            object[] read={null};T("SurvivalRecords").GetMethod("Read").Invoke(null,read);string json=JsonUtility.ToJson(read[0]);
            json=json.Replace(field=="version"?"\"version\":1,":"\"ruleset\":\"forsaken-v1\",","");File.WriteAllText(file,json);
            Assert.That(T("SurvivalRecords").GetMethod("Read").Invoke(null,read).ToString(),Is.EqualTo("Corrupt"));
        }
        [TestCase(-1f)][TestCase(float.NaN)][TestCase(float.PositiveInfinity)][TestCase(2000000000f)]
        public void InvalidRecordDurationCannotBeWritten(float seconds)
        {
            var record=Record(1,1);T("SurvivalRecord").GetField("seconds").SetValue(record,seconds);object[] args={record,null};
            Assert.That(T("SurvivalRecords").GetMethod("Submit").Invoke(null,args),Is.False);
        }
        [Test]public void LockedRecordCannotReplaceThePersistedBest()
        {
            object[] args={Record(100,2),null};T("SurvivalRecords").GetMethod("Submit").Invoke(null,args);
            string file=(string)T("SurvivalRecords").GetProperty("FilePath").GetValue(null);string before=File.ReadAllText(file);
            using(var locked=new FileStream(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {args=new object[]{Record(200,3),null};Assert.That(T("SurvivalRecords").GetMethod("Submit").Invoke(null,args),Is.False);}
            Assert.That(File.ReadAllText(file),Is.EqualTo(before));
            object[] read={null};Assert.That(T("SurvivalRecords").GetMethod("Read").Invoke(null,read).ToString(),Is.EqualTo("Ready"));
            var best=read[0].GetType().GetField("bestScore").GetValue(read[0]);Assert.That(T("SurvivalRecord").GetField("score").GetValue(best),Is.EqualTo(100));
        }
    }
}
