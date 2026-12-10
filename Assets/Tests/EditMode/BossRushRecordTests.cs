using System;using System.IO;using System.Linq;using NUnit.Framework;
namespace ShadowOfTheFallen.Tests{
public sealed class BossRushRecordTests{
static Type T(string n)=>AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name=="Assembly-CSharp").GetType(n,true);
string folder;object old;
[SetUp]public void Setup(){folder=Path.GetFullPath("Temp/RushRecords-"+Guid.NewGuid());Directory.CreateDirectory(folder);old=T("BossRushRecords").GetProperty("TestFolder").GetValue(null);T("BossRushRecords").GetProperty("TestFolder").SetValue(null,folder);}
[TearDown]public void Finish(){T("BossRushRecords").GetProperty("TestFolder").SetValue(null,old);Directory.Delete(folder,true);}
object Record(string weapon="katana",double seconds=100,int damage=10,bool complete=true){var t=T("BossRushRecord");var r=Activator.CreateInstance(t);t.GetField("weapon").SetValue(r,weapon);t.GetField("seconds").SetValue(r,seconds);t.GetField("damageTaken").SetValue(r,damage);t.GetField("completed").SetValue(r,complete);t.GetField("guardiansDefeated").SetValue(r,3);t.GetField("runId").SetValue(r,"test");t.GetField("timestamp").SetValue(r,"2026-12-10T00:00:00Z");return r;}
bool Submit(object r){object[] a={r,null};return (bool)T("BossRushRecords").GetMethod("Submit").Invoke(null,a);}
string Read(out object data){object[] a={null};string s=T("BossRushRecords").GetMethod("Read").Invoke(null,a).ToString();data=a[0];return s;}
string FilePath=>(string)T("BossRushRecords").GetProperty("FilePath").GetValue(null);
[Test]public void IndependentWeaponCategoriesRoundTrip(){Assert.That(Submit(Record()),Is.True);Assert.That(Submit(Record("spear",110)),Is.True);Assert.That(Read(out var d),Is.EqualTo("Ready"));var rows=(Array)d.GetType().GetField("best").GetValue(d);Assert.That(rows.Length,Is.EqualTo(2));}
[Test]public void FasterThenLessDamageThenEarlierTie(){var method=T("BossRushRecords").GetMethod("Compare");Assert.That(method.Invoke(null,new[]{Record(seconds:90),Record()}),Is.EqualTo(1));Assert.That(method.Invoke(null,new[]{Record(damage:2),Record()}),Is.EqualTo(1));Assert.That(method.Invoke(null,new[]{Record(),Record()}),Is.EqualTo(0));}
[Test]public void IncompleteRunCannotSubmit(){Assert.That(Submit(Record(complete:false)),Is.False);var r=Record();T("BossRushRecord").GetField("guardiansDefeated").SetValue(r,2);Assert.That(Submit(r),Is.False);Assert.That(File.Exists(FilePath),Is.False);}
[TestCase(0d)][TestCase(-1d)][TestCase(double.NaN)][TestCase(double.PositiveInfinity)][TestCase(100000d)][TestCase(.00001d)]
public void InvalidDurationsCannotWrite(double value){Assert.That(Submit(Record(seconds:value)),Is.False);Assert.That(File.Exists(FilePath),Is.False);}
[TestCase("version")][TestCase("ruleset")][TestCase("difficulty")]
public void MissingSchemaRejected(string field){Assert.That(Submit(Record()),Is.True);string json=File.ReadAllText(FilePath);json=System.Text.RegularExpressions.Regex.Replace(json,"\\\""+field+"\\\"\\s*:\\s*(?:\\\"[^\\\"]*\\\"|1),?","");File.WriteAllText(FilePath,json);Assert.That(Read(out _),Is.EqualTo("Corrupt"));}
[Test]public void CorruptPrimaryUsesValidBackup(){Submit(Record());Submit(Record(seconds:90));File.WriteAllText(FilePath,"broken");Assert.That(Read(out _),Is.EqualTo("Recovered"));File.WriteAllText(FilePath+".bak","broken");Assert.That(Read(out _),Is.EqualTo("Corrupt"));}
[Test]public void LockFailurePreservesPrimary(){Submit(Record());string before=File.ReadAllText(FilePath);using(var stream=new FileStream(FilePath,FileMode.Open,FileAccess.ReadWrite,FileShare.None))Assert.That(Submit(Record(seconds:80)),Is.False);Assert.That(File.ReadAllText(FilePath),Is.EqualTo(before));}
[Test]public void SurvivalFileIsNeverWritten(){string sentinel=Path.Combine(folder,"survival-v1.json");File.WriteAllText(sentinel,"unchanged");Submit(Record());Assert.That(File.ReadAllText(sentinel),Is.EqualTo("unchanged"));}
}}
