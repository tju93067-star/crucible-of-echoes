#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrucibleOfEchoes.Editor
{
    /// <summary>
    /// Unity Editor 自动化主场景装配与全量数据完整性校验器（支持菜单一键运行与命令行 Batchmode 自动化构建测试）。
    /// </summary>
    public static class CrucibleSceneBuilder
    {
        [MenuItem("万象熔炉 (Crucible)/1. 一键装配并打开主游戏场景 (SampleScene)")]
        public static void BuildAndSaveMainScene()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = 6.8f;
                cam.backgroundColor = new Color(0.05f, 0.04f, 0.08f, 1f);
                if (cam.GetComponent<CameraRig2D>() == null)
                    cam.gameObject.AddComponent<CameraRig2D>();
            }

            GameBootstrapper existing = UnityEngine.Object.FindAnyObjectByType<GameBootstrapper>();
            if (existing == null)
            {
                GameObject boot = new GameObject("CrucibleOfEchoes_Root");
                boot.AddComponent<GameBootstrapper>();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[CrucibleOfEchoes] 主游戏场景 Assets/Scenes/SampleScene.unity 自动装配完成！");
        }

        [MenuItem("万象熔炉 (Crucible)/2. 运行全量内容体量与无重复自检 (320武器/280饰品/120怪物/12首领)")]
        public static void RunFullIntegrityValidation()
        {
            var weapons = WeaponCatalog.All;
            var synergies = WeaponCatalog.Synergies;
            var relics = RelicCatalog.All;
            var monsters = MonsterAndBossCatalog.AllMonsters;
            var bosses = MonsterAndBossCatalog.AllBosses;
            var classes = LoreAndClassesDatabase.Classes;

            if (weapons.Count < 320) throw new Exception($"武器数量不足320: {weapons.Count}");
            if (synergies.Count < 64) throw new Exception($"共鸣数量不足64: {synergies.Count}");
            var paired = new HashSet<int>();
            foreach (var pr in GunPairs.All) if (!paired.Add(pr.A) || !paired.Add(pr.B) || !WeaponCatalog.Get(pr.A).IsSignature || !WeaponCatalog.Get(pr.B).IsSignature) throw new Exception($"合璧重复或不是名器: {pr.NameCn}");
            if (paired.Count != 56) throw new Exception($"有名器没配上搭档: {paired.Count}");
            if (relics.Count < 280) throw new Exception($"饰品法器数量不足280: {relics.Count}");
            if (monsters.Count < 120) throw new Exception($"怪物种类不足120: {monsters.Count}");
            if (bosses.Count < 12) throw new Exception($"核心首领不足12: {bosses.Count}");
            foreach (ChamberId ch in Enum.GetValues(typeof(ChamberId))) if (!bosses.Any(b => b.NativeChamber == ch)) throw new Exception($"这一层没有首领: {ch}");
            if (bosses.Count(b => b.NativeChamber == ChamberId.MyriadCrucibleCore) != 1) throw new Exception("最后一层必须只有一位最终首领");
            if (OldPages.All.Length != 20) throw new Exception($"残页不是 20 张: {OldPages.All.Length}");
            if (classes.Count < 10) throw new Exception($"可选职业不足10: {classes.Count}");

            HashSet<string> wpnIds = new HashSet<string>();
            foreach (var w in weapons)
            {
                if (!wpnIds.Add(w.Code)) throw new Exception($"重复武器编号: {w.Code}");
                Sprite sp = PixelArtFactory.GetWeaponSprite(w);
                if (sp == null) throw new Exception($"武器精灵生成失败: {w.NameCn}");
            }

            foreach (var m in monsters)
            {
                if (PixelArtFactory.GetMonsterSprite(m, 0) == null)
                    throw new Exception($"怪物精灵生成失败: {m.NameCn}");
            }

            foreach (var b in bosses)
            {
                if (PixelArtFactory.GetBossSprite(b, 0, false) == null)
                    throw new Exception($"Boss精灵生成失败: {b.NameCn}");
            }

            Debug.Log($"[CrucibleOfEchoes 自检通过] 武器:{weapons.Count} | 双器共鸣:{synergies.Count} | 饰品与法器:{relics.Count} | 怪物类型:{monsters.Count} | 首领:{bosses.Count} | 职业:{classes.Count}");
        }

        public static void BatchValidateAndBuildScene()
        {
            RunFullIntegrityValidation();
            BuildAndSaveMainScene();
        }

        [MenuItem("万象熔炉 (Crucible)/3. 一键启动试玩 (Open & Play)")]
        public static void OpenAndEnterPlayMode()
        {
            BuildAndSaveMainScene();
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlaying)
                    EditorApplication.isPlaying = true;
            };
        }
    }
}
#endif
