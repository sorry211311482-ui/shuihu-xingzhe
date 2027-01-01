#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.Boss;
using Xingzhe.Combat;
using Xingzhe.Player;
using Xingzhe.Presentation;
using Xingzhe.UI;

namespace Xingzhe.Editor
{
    public sealed class KuaihuolinSceneBuilder
    {
        private static readonly Color Stone = new Color(0.46f, 0.48f, 0.47f);
        private static readonly Color Timber = new Color(0.42f, 0.25f, 0.15f);
        private static readonly Color Ink = new Color(0.13f, 0.16f, 0.19f);
        private static readonly Color Linen = new Color(0.86f, 0.79f, 0.65f);
        private static readonly Color Red = new Color(0.65f, 0.18f, 0.14f);
        private static readonly Color Gold = new Color(0.89f, 0.64f, 0.35f);
        private readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();

        [MenuItem("Xingzhe/Build Kuaihuolin Greybox Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            // Leave the new scene unsaved so rebuilding can never overwrite a scene asset.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new KuaihuolinSceneBuilder().Assemble();
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private void Assemble()
        {
            var arena = new GameObject("快活林 · 主院").transform;
            BuildCourt(arena);
            Transform hero = Actor("武松", "wusong", KuaihuolinLayout.PlayerSpawn, 1.86f, 0.37f, Linen);
            var player = hero.gameObject.AddComponent<PlayerCombatDriver>();
            hero.gameObject.AddComponent<CombatAnimatorBridge>();
            Transform enemy = Actor("蒋门神", "jiangmenshen", KuaihuolinLayout.BossSpawn, 2.1f, 0.48f, Ink);
            enemy.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var boss = enemy.gameObject.AddComponent<JiangMenshenDriver>();
            var encounter = enemy.gameObject.AddComponent<KuaihuolinEncounterDriver>();
            enemy.gameObject.AddComponent<CombatAnimatorBridge>();
            enemy.gameObject.AddComponent<AudioCuePlaceholder>();
            enemy.gameObject.AddComponent<KuaihuolinHudRuntime>();

            var pillars = new Collider[2];
            var vats = new Hurtbox[2];
            var brokenVats = new Transform[2];
            var tables = new Transform[2];
            var stools = new Transform[2];
            var jars = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                string suffix = (i + 1).ToString();
                const float diameter = KuaihuolinLayout.PillarRadius * 2f;
                ArenaPoint pillarPoint = KuaihuolinLayout.Pillar(i);
                GameObject pillar = Model(arena, "立柱 " + suffix, "arena_pillar", pillarPoint, solid: true)
                    ?? Part(arena, "立柱 " + suffix, PrimitiveType.Cylinder,
                        At(pillarPoint, 1.8f), new Vector3(diameter, 3.6f, diameter), Red, true);
                pillars[i] = pillar.GetComponentInChildren<Collider>();

                string vatName = i == 0 ? "大酒缸 A" : "大酒缸 B";
                ArenaPoint vatPoint = KuaihuolinLayout.Vat(i);
                GameObject vat = Model(arena, vatName, "wine_vat_intact", vatPoint, solid: true);
                if (vat == null)
                {
                    vat = Part(arena, vatName, PrimitiveType.Cylinder,
                        At(vatPoint, 0.7f), new Vector3(1.5f, 1.4f, 1.5f), Ink, true);
                    Part(vat.transform, "缸口", PrimitiveType.Cylinder, new Vector3(0f, 1f, 0f),
                        new Vector3(1.04f, 0.12f, 1.04f), Gold);
                }
                vats[i] = vat.AddComponent<Hurtbox>();
                var broken = Model(arena, "酒缸碎片 " + suffix, "wine_vat_broken", vatPoint);
                if (broken != null)
                {
                    broken.SetActive(false);
                    brokenVats[i] = broken.transform;
                }

                tables[i] = Furniture(arena, "八仙桌 " + suffix, KuaihuolinLayout.Table(i), true);
                stools[i] = Furniture(arena, "木凳 " + suffix, KuaihuolinLayout.Stool(i), false);
                jars[i] = Model(arena, "小酒坛 " + suffix, "wine_jar", KuaihuolinLayout.Jar(i))?.transform;
                if (jars[i] != null)
                    continue;
                jars[i] = Group(arena, "小酒坛 " + suffix, KuaihuolinLayout.Jar(i));
                Part(jars[i], "坛身", PrimitiveType.Sphere, new Vector3(0f, 0.3f, 0f),
                    new Vector3(0.55f, 0.6f, 0.55f), Timber);
                Part(jars[i], "红布封口", PrimitiveType.Cylinder, new Vector3(0f, 0.58f, 0f),
                    new Vector3(0.35f, 0.13f, 0.35f), Red);
            }

            var binding = new SerializedObject(boss);
            Field(binding, "_player").objectReferenceValue = player;
            Assign(binding, "_pillars", pillars);
            Assign(binding, "_wineVats", vats);
            Assign(binding, "_stools", stools);
            Assign(binding, "_wineJars", jars);
            binding.ApplyModifiedPropertiesWithoutUndo();

            var transition = new SerializedObject(encounter);
            Assign(transition, "_tables", tables);
            Assign(transition, "_brokenVats", brokenVats);
            AddOpening(arena, hero, transition);
            transition.ApplyModifiedPropertiesWithoutUndo();
            AddView(hero, encounter);
        }

        private void AddOpening(Transform arena, Transform hero, SerializedObject encounter)
        {
            // Planar contact in the prologue. Decorative proxies have no physics drivers.
            var guards = new Transform[2];
            for (int i = 0; i < guards.Length; i++)
            {
                var guard = Group(arena, i == 0 ? "护院拳手" : "持凳护院", default);
                Part(guard, "短褐", PrimitiveType.Capsule, new Vector3(0f, 0.75f, 0f),
                    new Vector3(0.7f, 1.5f, 0.7f), i == 0 ? Timber : Red);
                Part(guard, "头", PrimitiveType.Sphere, new Vector3(0f, 1.6f, 0f),
                    new Vector3(0.45f, 0.45f, 0.45f), Linen);
                if (i == 1)
                    Part(guard, "木凳", PrimitiveType.Cube, new Vector3(0.42f, 1f, 0.35f),
                        new Vector3(1.1f, 0.14f, 0.4f), Gold);
                guard.gameObject.SetActive(false);
                guards[i] = guard;
            }
            Assign(encounter, "_guards", guards);
            Transform stool = Furniture(arena, "护院掉落木凳", default, false);
            stool.gameObject.SetActive(false);
            Field(encounter, "_droppedStool").objectReferenceValue = stool;
            var bowls = new Transform[3];
            Model(arena, "无三不过望 · 酒棚", "wine_stall_awning", new ArenaPoint(-2.8f, -3.1f), turn: true);
            Part(arena, "酒肆长案", PrimitiveType.Cube, new Vector3(-1.6f, 0.5f, -3.5f),
                new Vector3(1.8f, 1f, 0.7f), Timber);
            for (int i = 0; i < bowls.Length; i++)
                bowls[i] = Part(arena, "烈酒 " + (i + 1), PrimitiveType.Cylinder,
                    new Vector3(-2.1f + i * 0.5f, 1.09f, -3.5f), new Vector3(0.34f, 0.18f, 0.34f), Gold).transform;
            Assign(encounter, "_bowls", bowls);
            var staff = Model(hero, "哨棒", "qimei_staff", default);
            if (staff != null)
                staff.transform.localPosition = new Vector3(0.5f, 0.08f, 0.2f);
            else
                staff = Part(hero, "哨棒", PrimitiveType.Cylinder, new Vector3(0.5f, 1f, 0.2f),
                    new Vector3(0.065f, 2f, 0.065f), Timber);
            var blade = Model(hero, "戒刀", "xingzhe_blade", default);
            if (blade != null)
                blade.transform.localPosition = new Vector3(0.5f, 0.82f, 0.2f);
            else
                blade = Part(hero, "戒刀", PrimitiveType.Cube, new Vector3(0.5f, 1.25f, 0.2f),
                    new Vector3(0.09f, 0.82f, 0.04f), Stone);
            staff.SetActive(false);
            blade.SetActive(false);
            Assign(encounter, "_weapons", new[] { staff.transform, blade.transform });
        }

        // Keep imported coordinates, materials and prefab linkage below a metre-space gameplay root.
        // A single missing export, invalid prefab or absent solid proxy only falls back for that object.
        private static GameObject Model(Transform parent, string name, string id, ArenaPoint point,
            bool solid = false, bool turn = false)
        {
            string path = BlenderExportManifest.ModelDirectory + id + ".fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || prefab.GetComponentInChildren<Renderer>() == null ||
                (solid && prefab.GetComponentInChildren<Collider>() == null))
                return null;
            var instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (instance == null)
                return null;

            Transform root = Group(parent, name, point);
            if (turn)
                root.localRotation = Quaternion.Euler(0f, 180f, 0f);
            instance.transform.SetParent(root, false);
            return root.gameObject;
        }

        private void BuildCourt(Transform court)
        {
            const float width = KuaihuolinLayout.Width;
            const float depth = KuaihuolinLayout.Depth;
            Part(court, "青石场地", PrimitiveType.Cube, new Vector3(0f, -0.1f, 0f),
                new Vector3(width, 0.2f, depth), Stone, true);
            // The 6 m deep gatehouse sits just beyond the north fence, leaving the court unobstructed.
            var gate = Model(court, "醉仙居", "zuixianju_gatehouse",
                new ArenaPoint(0f, depth * 0.5f + 3f), turn: true);
            for (int side = -1; side <= 1; side += 2)
            {
                Part(court, side < 0 ? "西栅" : "东栅", PrimitiveType.Cube,
                    new Vector3(side * (width + 0.2f) * 0.5f, 0.5f, 0f), new Vector3(0.2f, 1f, depth), Timber, true);
                Part(court, side < 0 ? "南栅" : "北栅", PrimitiveType.Cube,
                    new Vector3(0f, 0.5f, side * (depth + 0.2f) * 0.5f), new Vector3(width, 1f, 0.2f), Timber, true);
                if (gate == null)
                    Part(court, "醉仙居 · 门柱", PrimitiveType.Cube,
                        new Vector3(side * 2.4f, 2.1f, depth * 0.5f), new Vector3(0.32f, 4.2f, 0.32f), Timber);
            }
            if (gate == null)
                Part(court, "醉仙居 · 门楣", PrimitiveType.Cube,
                    new Vector3(0f, 3.85f, depth * 0.5f), new Vector3(6.4f, 0.5f, 0.55f), Red);
        }

        private Transform Actor(string name, string id, ArenaPoint spawn, float height, float radius, Color robe)
        {
            Transform actor = Group(null, name, spawn);
            var controller = actor.gameObject.AddComponent<CharacterController>();
            controller.height = height;
            controller.radius = radius;
            controller.center = new Vector3(0f, height * 0.5f, 0f);
            actor.gameObject.AddComponent<Hurtbox>();
            actor.gameObject.AddComponent<HitboxController>();

            // The root controller is the only collider. Its origin stays at the feet.
            if (Model(actor, "外观", id, default, turn: true) != null)
                return actor;

            float diameter = radius * 2f;
            Part(actor, "衣袍", PrimitiveType.Capsule, new Vector3(0f, height * 0.43f, 0f),
                new Vector3(diameter, height * 0.86f, diameter), robe);
            Part(actor, "头", PrimitiveType.Sphere, new Vector3(0f, height * 0.87f, 0f),
                new Vector3(0.49f, height * 0.26f, 0.49f), Timber);
            Part(actor, "腰带", PrimitiveType.Cylinder, new Vector3(0f, height * 0.45f, 0f),
                new Vector3(diameter + 0.02f, 0.13f, diameter + 0.02f), Red);
            Part(actor, "前襟", PrimitiveType.Cube, new Vector3(0f, height * 0.6f, radius - 0.03f),
                new Vector3(0.1f, 0.36f, 0.08f), Gold);
            return actor;
        }

        private Transform Furniture(Transform parent, string name, ArenaPoint point, bool table)
        {
            GameObject model = Model(parent, name, table ? "baxian_table" : "wooden_stool", point, solid: table);
            if (model != null)
                return model.transform;
            Transform root = Group(parent, name, point);
            float height = table ? 0.8f : 0.4f;
            float width = table ? 1.6f : 1.1f;
            float depth = table ? 1.6f : 0.4f;
            Part(root, "面板", PrimitiveType.Cube, new Vector3(0f, height, 0f),
                new Vector3(width, 0.12f, depth), table ? Timber : Gold, table);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    Part(root, "腿", PrimitiveType.Cube, new Vector3(x * width * 0.4f, height * 0.5f, z * depth * 0.35f),
                        new Vector3(0.1f, height, 0.1f), Timber);
            return root;
        }

        private static void AddView(Transform hero, KuaihuolinEncounterDriver encounter)
        {
            var view = new GameObject("Main Camera") { tag = "MainCamera" };
            view.transform.SetParent(hero, false);
            view.transform.localPosition = new Vector3(0.72f, 2.2f, -3.1f);
            view.transform.localRotation = Quaternion.Euler(11f, -5f, 0f);
            var camera = view.AddComponent<Camera>();
            camera.fieldOfView = 55f;
            camera.nearClipPlane = 0.08f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Linen;
            view.AddComponent<AudioListener>();
            view.AddComponent<CameraImpulseBridge>().Bind(encounter);

            var sun = new GameObject("午后斜阳").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.localRotation = Quaternion.Euler(42f, -35f, 0f);
            sun.color = new Color(1f, 0.88f, 0.7f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
        }

        private static Vector3 At(ArenaPoint point, float y) => new Vector3(point.X, y, point.Z);

        private static Transform Group(Transform parent, string name, ArenaPoint point)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = At(point, 0f);
            return group;
        }

        private GameObject Part(Transform parent, string name, PrimitiveType type,
            Vector3 position, Vector3 size, Color tint, bool solid = false)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            if (type == PrimitiveType.Cylinder || type == PrimitiveType.Capsule)
                size.y *= 0.5f;
            part.transform.localScale = size;
            if (!solid)
                UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());

            // Clone the active pipeline's primitive material, never edit a shared project asset.
            var renderer = part.GetComponent<Renderer>();
            if (!_materials.TryGetValue(tint, out Material material))
            {
                material = new Material(renderer.sharedMaterial) { name = name, color = tint };
                _materials.Add(tint, material);
            }
            renderer.sharedMaterial = material;
            return part;
        }

        private static SerializedProperty Field(SerializedObject owner, string name) =>
            owner.FindProperty(name) ?? throw new InvalidOperationException("Missing serialized field " + name);

        private static void Assign(SerializedObject owner, string name, UnityEngine.Object[] objects)
        {
            SerializedProperty property = Field(owner, name);
            property.arraySize = objects.Length;
            for (int i = 0; i < objects.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = objects[i];
        }
    }
}
#endif
