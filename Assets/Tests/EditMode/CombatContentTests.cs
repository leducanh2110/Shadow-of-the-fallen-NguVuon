using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ShadowOfTheFallen.Tests
{
    public sealed class CombatContentTests
    {
        static Type Runtime(string name)=>AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name=="Assembly-CSharp").GetType(name,true);
        [TestCase("GameSession")][TestCase("RunMenus")]
        public void SessionAndMenuCataloguesRecognizeAllWeapons(string component)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Bosses/GameSession.prefab");var array=new SerializedObject(prefab.GetComponent(Runtime(component))).FindProperty("catalog");
            var ids=Enumerable.Range(0,array.arraySize).Select(i=>new SerializedObject(array.GetArrayElementAtIndex(i).objectReferenceValue).FindProperty("id").stringValue).ToArray();
            foreach(string id in new[]{"katana","reinforced_katana","shadow_blade","greatsword","spear","dual_blades"})Assert.That(ids,Does.Contain(id));
            Assert.That(ids.Distinct().Count(),Is.EqualTo(ids.Length));
        }
        [TestCase("greatsword")][TestCase("spear")][TestCase("dual_blades")]
        public void ExpandedWeaponHasUsableCombatAndPresentation(string id)
        {
            var profile=AssetDatabase.LoadAssetAtPath("Assets/Data/Combat/Weapons/"+id+".asset",Runtime("WeaponProfile"));
            Assert.That(profile,Is.Not.Null);Assert.That(Runtime("WeaponProfile").GetProperty("IsValid").GetValue(profile),Is.True);
            var so=new SerializedObject(profile);foreach(string field in new[]{"inHand","swing","impact"})Assert.That(so.FindProperty(field).objectReferenceValue,Is.Not.Null,field);
            var item=AssetDatabase.LoadAssetAtPath("Assets/Data/Items/"+id+".asset",Runtime("ItemDefinition"));
            Assert.That(new SerializedObject(item).FindProperty("combat").objectReferenceValue,Is.SameAs(profile));
        }
        [TestCase(-.1f,.5f)][TestCase(.6f,.3f)][TestCase(.3f,1.2f)]
        public void InvalidActiveWindowCannotEnterProfileCombat(float start,float end)
        {
            var type=Runtime("WeaponProfile");var p=ScriptableObject.CreateInstance(type);
            try{var combo=(Array)type.GetField("combo").GetValue(p);var strike=combo.GetValue(0);strike.GetType().GetField("activeStart").SetValue(strike,start);strike.GetType().GetField("activeEnd").SetValue(strike,end);Assert.That(type.GetProperty("IsValid").GetValue(p),Is.False);}
            finally{UnityEngine.Object.DestroyImmediate(p);}
        }
        [Test]
        public void MissingComboCannotEnterProfileCombat()
        {
            var type=Runtime("WeaponProfile");var p=ScriptableObject.CreateInstance(type);
            try{type.GetField("combo").SetValue(p,null);Assert.That(type.GetProperty("IsValid").GetValue(p),Is.False);}
            finally{UnityEngine.Object.DestroyImmediate(p);}
        }
        [TestCase("ReptileGuard")][TestCase("EmberArcher")][TestCase("SpiderAssassin")][TestCase("CyclopeBrute")]
        public void ExpandedEnemyHasProfileLootAndDirectionalAnimation(string name)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/"+name+".prefab");Assert.That(prefab,Is.Not.Null);
            var brain=prefab.GetComponent(Runtime("EnemyBrain"));var profile=new SerializedObject(brain).FindProperty("profile").objectReferenceValue;Assert.That(profile,Is.Not.Null);
            var data=new SerializedObject(profile);Assert.That(data.FindProperty("maximumHealth").intValue,Is.GreaterThan(0));Assert.That(data.FindProperty("windup").floatValue,Is.GreaterThanOrEqualTo(.4f));
            Assert.That(new SerializedObject(prefab.GetComponent(Runtime("EnemyLoot"))).FindProperty("table").objectReferenceValue,Is.Not.Null);
            var animator=prefab.GetComponentInChildren<Animator>(true);Assert.That(animator.runtimeAnimatorController.animationClips.Length,Is.GreaterThanOrEqualTo(8));
            Assert.That(animator.runtimeAnimatorController.animationClips.All(c=>AnimationUtility.GetObjectReferenceCurveBindings(c).Length>0),Is.True);
        }
    }
}
