using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Rendering;

public static class DeflectArenaSetup
{
    const string SceneDir = "Assets/Scenes";
    const string MainPath = SceneDir + "/MainMenu.unity";
    const string ArenaPath = SceneDir + "/ArenaScene.unity";
    const string TrainingPath = SceneDir + "/TrainingScene.unity";
    static InputActionAsset actions;
    static TMP_FontAsset font;
    static Material spriteMaterial;
    static Sprite fallback;

    [MenuItem("Tools/Deflect Arena/Build Scenes and Settings")]
    public static void Build()
    {
        actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Input/PlayerInputActions.inputactions");
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/PixeloidSans_FontAsset.asset");
        spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
        fallback = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        BuildMenu(); BuildArena(); ConfigureBuildSettings(); AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("Deflect Arena: cenas, UI, Input System e Build Settings configurados.");
    }

    [MenuItem("Tools/Deflect Arena/Adapt Current Arena HUD and Aim")]
    public static void AdaptCurrentArena()
    {
        var scene=EditorSceneManager.OpenScene(ArenaPath,OpenSceneMode.Single);
        actions=AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Input/PlayerInputActions.inputactions");
        foreach(var player in UnityEngine.Object.FindObjectsByType<ArenaPlayerController>())
        {
            var weapon=player.Weapon;
            if(weapon==null)continue;
            var pivotObject=new GameObject("AimPivot");var pivot=pivotObject.transform;
            pivot.SetParent(weapon.parent,false);pivot.localPosition=weapon.localPosition;pivot.localRotation=Quaternion.identity;
            weapon.SetParent(pivot,false);weapon.localPosition=Vector3.zero;weapon.localRotation=Quaternion.identity;
            player.AimPivot=pivot;player.WeaponRenderer=weapon.GetComponent<SpriteRenderer>();
            var muzzle=new GameObject("Muzzle").transform;muzzle.SetParent(weapon,false);muzzle.localPosition=new Vector3(.6f,0,0);player.Muzzle=muzzle;
            EditorUtility.SetDirty(player);
        }
        var hud=UnityEngine.Object.FindAnyObjectByType<ArenaHUD>();
        if(hud!=null)
        {
            var canvas=UnityEngine.Object.FindAnyObjectByType<Canvas>();
            if(canvas!=null)
            {
                var row=new GameObject("EnergyBlocks",typeof(RectTransform),typeof(Image));row.transform.SetParent(canvas.transform,false);
                var rt=row.GetComponent<RectTransform>();rt.anchorMin=rt.anchorMax=new Vector2(.5f,1);rt.pivot=new Vector2(.5f,0);rt.anchoredPosition=new Vector2(-185,-25);rt.sizeDelta=new Vector2(252,22);
                var blocks=new Image[10];
                for(int i=0;i<blocks.Length;i++)
                {
                    var block=new GameObject("Energy_"+(i+1).ToString("00"),typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));block.transform.SetParent(row.transform,false);
                    var br=block.GetComponent<RectTransform>();br.anchorMin=br.anchorMax=new Vector2(0,.5f);br.pivot=new Vector2(0,.5f);br.anchoredPosition=new Vector2(i*25,0);br.sizeDelta=new Vector2(21,18);
                    blocks[i]=block.GetComponent<Image>();blocks[i].color=Color.white;blocks[i].raycastTarget=false;
                }
                hud.EnergyBlocks=blocks;EditorUtility.SetDirty(hud);
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        Debug.Log("Arena atual adaptada: pivots, muzzle e energia em 10 blocos.");
    }

    [MenuItem("Tools/Deflect Arena/Create Combat Prefabs and FX")]
    public static void CreateCombatAssetsAndWireScene()
    {
        const string prefabDir = "Assets/Prefabs";
        if (!AssetDatabase.IsValidFolder(prefabDir)) AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");

        var weaponSprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Armas.aseprite").OfType<Sprite>().ToArray();
        Sprite SpriteNamed(string name) => weaponSprites.FirstOrDefault(s => s.name == name);
        var markShot = SpriteNamed("Armas_2");
        var nativeShot = SpriteNamed("Armas_3");
        var saber = SpriteNamed("Armas_4");
        if (markShot == null || nativeShot == null || saber == null)
            throw new System.InvalidOperationException("Não encontrei Armas_2, Armas_3 e Armas_4 no spritesheet Armas.aseprite.");

        var spriteMat = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
        var particleMat = GetParticleMaterial();
        var trailMark = CreateProjectilePrefab("Projectile_Mark", markShot, spriteMat, particleMat);
        var trailNative = CreateProjectilePrefab("Projectile_Nativo", nativeShot, spriteMat, particleMat);
        var wallMarkFx = CreateParticlePrefab("FX_ImpactoParede_Mark", particleMat, 10, .24f, 3.2f, .08f, 0, false, Color.white);
        var wallNativoFx = CreateParticlePrefab("FX_ImpactoParede_Nativo", particleMat, 10, .24f, 3.2f, .08f, 0, false, Color.black);
        var deathMarkFx = CreateParticlePrefab("FX_Morte_Mark", particleMat, 18, .6f, 4.0f, .12f, 1, false, Color.white);
        var deathNativoFx = CreateParticlePrefab("FX_Morte_Nativo", particleMat, 18, .6f, 4.0f, .12f, 1, false, Color.black);

        var scene = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Single);
        var players = UnityEngine.Object.FindObjectsByType<ArenaPlayerController>();
        foreach (var player in players)
        {
            if (player.AimPivot == null) continue;
            var saberObject = player.SabrePivot != null ? player.SabrePivot.gameObject : new GameObject("Sabre");
            saberObject.name = "Sabre";
            saberObject.transform.SetParent(player.AimPivot, false);
            saberObject.transform.localPosition = new Vector3(.25f, 0, 0);
            saberObject.transform.localScale = new Vector3(.42f, .42f, 1);
            var sr = saberObject.GetComponent<SpriteRenderer>();
            if (sr == null) sr = saberObject.AddComponent<SpriteRenderer>();
            sr.sprite = saber; sr.sharedMaterial = spriteMat; sr.color = Color.white; sr.sortingOrder = 7; sr.enabled = false;
            player.SabrePivot = saberObject.transform; player.SabreRenderer = sr;
            EditorUtility.SetDirty(player);
        }
        var manager = UnityEngine.Object.FindAnyObjectByType<ArenaGameManager>();
        if (manager != null)
        {
            manager.ProjectileMarkPrefab = trailMark; manager.ProjectileNativoPrefab = trailNative;
            manager.ImpactMarkPrefab = wallMarkFx; manager.ImpactNativoPrefab = wallNativoFx;
            manager.DeathMarkPrefab = deathMarkFx; manager.DeathNativoPrefab = deathNativoFx;
            EditorUtility.SetDirty(manager);
        }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("Deflect Arena: prefabs de projétil, efeitos adaptados sem shader de paleta e sabres Armas_4 conectados.");
    }

    [MenuItem("Tools/Deflect Arena/Create Local Training Scene")]
    public static void CreateLocalTrainingScene()
    {
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/PixeloidSans_FontAsset.asset");
        var scene = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Single);
        var manager = UnityEngine.Object.FindAnyObjectByType<ArenaGameManager>();
        if (manager == null) throw new System.InvalidOperationException("ArenaGameManager não foi encontrado na ArenaScene.");
        manager.OfflineTestMode = true;
        if (manager.P1 != null) manager.P1.IsLocal = true;
        if (manager.P2 != null) manager.P2.IsLocal = false;
        var hud = UnityEngine.Object.FindAnyObjectByType<ArenaHUD>();
        if (hud != null && hud.Status != null) hud.Status.text = "TREINO LOCAL — sem rede";
        var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
        if (canvas != null)
        {
            var old = canvas.transform.Find("TrainingControls");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            Text(canvas.transform, "TrainingControls", "WASD mover   |   Mouse mirar   |   LMB laser   |   RMB sabre   |   H dano   |   R reiniciar treino", 22,
                new Vector2(.5f, 0), new Vector2(1500, 42), new Vector2(0, 82));
        }
        EditorUtility.SetDirty(manager);
        if (manager.P1 != null) EditorUtility.SetDirty(manager.P1);
        if (manager.P2 != null) EditorUtility.SetDirty(manager.P2);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, TrainingPath);
        AssetDatabase.SaveAssets();
        Debug.Log("TrainingScene criada. Ela roda sem UDP e mantém Nativo parado como alvo de teste.");
    }

    sealed class TransformSnapshot
    {
        public Vector3 Position, Scale;
        public Quaternion Rotation;
    }
    sealed class PlayerSetupSnapshot
    {
        public readonly System.Collections.Generic.Dictionary<string, TransformSnapshot> Transforms = new System.Collections.Generic.Dictionary<string, TransformSnapshot>();
        public Vector2 BodyColliderOffset;
        public int PlayerIndex, HP;
        public float Energy, BodyColliderRadius, SabreRotationAngle, Speed, ShotCost, Recharge, FireInterval, OverheatTime;
        public Vector2 AimDirection;
        public bool HasSabreHitbox, SabreHitboxIsTrigger;
        public int SabreHitboxShape;
        public float SabreHitboxRadius;
        public Vector2 SabreHitboxSize, SabreHitboxOffset;
    }

    [MenuItem("Tools/Deflect Arena/Apply Training Setup to Online Arena")]
    public static void ApplyTrainingSetupToOnlineArena()
    {
        var training = EditorSceneManager.OpenScene(TrainingPath, OpenSceneMode.Single);
        var trainingEnergyRow = FindEnergyRow();
        Vector2 energyAnchorMin = trainingEnergyRow ? trainingEnergyRow.anchorMin : new Vector2(.5f, 1);
        Vector2 energyAnchorMax = trainingEnergyRow ? trainingEnergyRow.anchorMax : new Vector2(.5f, 1);
        Vector2 energyPivot = trainingEnergyRow ? trainingEnergyRow.pivot : new Vector2(.5f, 0);
        Vector2 energySize = trainingEnergyRow ? trainingEnergyRow.sizeDelta : new Vector2(252, 22);
        Vector2 energyPosition = trainingEnergyRow ? trainingEnergyRow.anchoredPosition : new Vector2(-190, -25);
        var setups = new System.Collections.Generic.Dictionary<string, PlayerSetupSnapshot>();
        foreach (var source in UnityEngine.Object.FindObjectsByType<ArenaPlayerController>())
        {
            var snapshot = new PlayerSetupSnapshot
            {
                PlayerIndex = source.PlayerIndex, HP = source.HP, Energy = source.Energy, AimDirection = source.AimDirection,
                SabreRotationAngle = source.SabreRotationAngle, Speed = source.Speed, ShotCost = source.ShotCost,
                Recharge = source.Recharge, FireInterval = source.FireInterval, OverheatTime = source.OverheatTime
            };
            foreach (Transform child in source.GetComponentsInChildren<Transform>(true))
            {
                string path = RelativePath(source.transform, child);
                snapshot.Transforms[path] = new TransformSnapshot { Position = child.localPosition, Rotation = child.localRotation, Scale = child.localScale };
            }
            var circle = source.GetComponent<CircleCollider2D>();
            if (circle != null) { snapshot.BodyColliderOffset = circle.offset; snapshot.BodyColliderRadius = circle.radius; }
            if (source.SabreCollider is CircleCollider2D sourceCircle)
            {
                snapshot.HasSabreHitbox = true; snapshot.SabreHitboxShape = 1; snapshot.SabreHitboxRadius = sourceCircle.radius;
                snapshot.SabreHitboxOffset = sourceCircle.offset; snapshot.SabreHitboxIsTrigger = sourceCircle.isTrigger;
            }
            else if (source.SabreCollider is BoxCollider2D sourceBox)
            {
                snapshot.HasSabreHitbox = true; snapshot.SabreHitboxShape = 2; snapshot.SabreHitboxSize = sourceBox.size;
                snapshot.SabreHitboxOffset = sourceBox.offset; snapshot.SabreHitboxIsTrigger = sourceBox.isTrigger;
            }
            setups[source.name] = snapshot;
        }

        var arena = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Single);
        var arenaEnergyRow = FindEnergyRow();
        if (arenaEnergyRow != null)
        {
            arenaEnergyRow.anchorMin = energyAnchorMin; arenaEnergyRow.anchorMax = energyAnchorMax;
            arenaEnergyRow.pivot = energyPivot; arenaEnergyRow.sizeDelta = energySize; arenaEnergyRow.anchoredPosition = energyPosition;
            EditorUtility.SetDirty(arenaEnergyRow);
        }
        foreach (var target in UnityEngine.Object.FindObjectsByType<ArenaPlayerController>())
        {
            if (!setups.TryGetValue(target.name, out var snapshot)) continue;
            foreach (var pair in snapshot.Transforms)
            {
                Transform destination = pair.Key == "." ? target.transform : target.transform.Find(pair.Key);
                if (destination == null) { Debug.LogWarning("Não encontrei " + target.name + "/" + pair.Key + " na ArenaScene."); continue; }
                destination.localPosition = pair.Value.Position;
                destination.localRotation = pair.Value.Rotation;
                destination.localScale = pair.Value.Scale;
            }
            var bodyCollider = target.GetComponent<CircleCollider2D>();
            if (bodyCollider != null) { bodyCollider.offset = snapshot.BodyColliderOffset; bodyCollider.radius = snapshot.BodyColliderRadius; }
            target.PlayerIndex = snapshot.PlayerIndex; target.HP = snapshot.HP; target.Energy = snapshot.Energy; target.AimDirection = snapshot.AimDirection;
            target.SabreRotationAngle = snapshot.SabreRotationAngle; target.Speed = snapshot.Speed; target.ShotCost = snapshot.ShotCost;
            target.Recharge = snapshot.Recharge; target.FireInterval = snapshot.FireInterval; target.OverheatTime = snapshot.OverheatTime;
            ConfigureSabreHitbox(target, snapshot);
            EditorUtility.SetDirty(target);
        }
        EditorSceneManager.MarkSceneDirty(arena);
        EditorSceneManager.SaveScene(arena);

        var trainingAgain = EditorSceneManager.OpenScene(TrainingPath, OpenSceneMode.Single);
        var trainingManager = UnityEngine.Object.FindAnyObjectByType<ArenaGameManager>();
        if (trainingManager != null)
        {
            trainingManager.ProjectileMarkPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Projectile_Mark.prefab");
            trainingManager.ProjectileNativoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Projectile_Nativo.prefab");
            trainingManager.ImpactMarkPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FX_ImpactoParede_Mark.prefab");
            trainingManager.ImpactNativoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FX_ImpactoParede_Nativo.prefab");
            trainingManager.DeathMarkPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FX_Morte_Mark.prefab");
            trainingManager.DeathNativoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FX_Morte_Nativo.prefab");
            EditorUtility.SetDirty(trainingManager);
        }
        foreach (var player in UnityEngine.Object.FindObjectsByType<ArenaPlayerController>())
        {
            if (setups.TryGetValue(player.name, out var snapshot))
            {
                player.SabreRotationAngle = snapshot.SabreRotationAngle;
                ConfigureSabreHitbox(player, snapshot);
            }
            EditorUtility.SetDirty(player);
        }
        var controls = trainingAgain.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true)).FirstOrDefault(text => text.name == "TrainingControls");
        if (controls != null) controls.text = "WASD mover   |   Mouse mirar   |   LMB laser   |   RMB sabre   |   Espaço alterna Mark/Nativo   |   H dano   |   R revanche";
        EditorSceneManager.MarkSceneDirty(trainingAgain);
        EditorSceneManager.SaveScene(trainingAgain);
        AssetDatabase.SaveAssets();
        Debug.Log("Transforms e colliders de Mark/Nativo sincronizados da TrainingScene para a ArenaScene; hitboxes do sabre conectadas.");
    }

    static void ConfigureSabreHitbox(ArenaPlayerController player, PlayerSetupSnapshot snapshot)
    {
        if (player == null || player.SabrePivot == null) return;
        Collider2D hitbox = null;
        if (snapshot != null && snapshot.HasSabreHitbox && snapshot.SabreHitboxShape == 1)
        {
            var wrongType = player.SabrePivot.GetComponent<BoxCollider2D>();
            if (wrongType != null) UnityEngine.Object.DestroyImmediate(wrongType);
            var circle = player.SabrePivot.GetComponent<CircleCollider2D>();
            if (circle == null) circle = player.SabrePivot.gameObject.AddComponent<CircleCollider2D>();
            circle.radius = snapshot.SabreHitboxRadius; circle.offset = snapshot.SabreHitboxOffset; circle.isTrigger = snapshot.SabreHitboxIsTrigger;
            hitbox = circle;
        }
        else if (snapshot != null && snapshot.HasSabreHitbox && snapshot.SabreHitboxShape == 2)
        {
            var wrongType = player.SabrePivot.GetComponent<CircleCollider2D>();
            if (wrongType != null) UnityEngine.Object.DestroyImmediate(wrongType);
            var box = player.SabrePivot.GetComponent<BoxCollider2D>();
            if (box == null) box = player.SabrePivot.gameObject.AddComponent<BoxCollider2D>();
            box.size = snapshot.SabreHitboxSize; box.offset = snapshot.SabreHitboxOffset; box.isTrigger = snapshot.SabreHitboxIsTrigger;
            hitbox = box;
        }
        else hitbox = player.SabreCollider != null ? player.SabreCollider : player.SabrePivot.GetComponent<Collider2D>();
        if (hitbox == null)
        {
            var circle = player.SabrePivot.gameObject.AddComponent<CircleCollider2D>();
            circle.radius = .45f; circle.isTrigger = true; hitbox = circle;
        }
        hitbox.enabled = false;
        hitbox.gameObject.layer = 2;
        player.SabreCollider = hitbox;
    }

    static RectTransform FindEnergyRow()
    {
        var hud = UnityEngine.Object.FindAnyObjectByType<ArenaHUD>();
        if (hud == null || hud.EnergyBlocks == null || hud.EnergyBlocks.Length == 0 || hud.EnergyBlocks[0] == null) return null;
        var root=hud.EnergyBlocks[0].transform.parent as RectTransform;
        if(root!=null&&root.name=="blocos")root=root.parent as RectTransform;
        return root;
    }

    public static void ApplyLatestCombatSetupToOnlineArena()
    {
        CreateCombatAssetsAndWireScene();
        ApplyTrainingSetupToOnlineArena();
    }

    static string RelativePath(Transform root, Transform child)
    {
        if (root == child) return ".";
        var names = new System.Collections.Generic.List<string>();
        for (var current = child; current != null && current != root; current = current.parent) names.Add(current.name);
        names.Reverse();
        return string.Join("/", names);
    }

    static Material GetParticleMaterial()
    {
        const string path = "Assets/Materials/DeflectArenaParticles.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) { ConfigureParticleMaterial(material); return material; }
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader != null)
        {
            material = new Material(shader) { name = "DeflectArenaParticles" };
            ConfigureParticleMaterial(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
        return AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
    }

    static void ConfigureParticleMaterial(Material material)
    {
        if (material == null || !material.HasProperty("_Surface")) return;
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0);
        material.SetColor("_BaseColor", Color.white);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
    }

    static GameObject CreateProjectilePrefab(string name, Sprite sprite, Material spriteMat, Material particleMat)
    {
        var root = new GameObject(name);
        var sr = root.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sharedMaterial = spriteMat; sr.color = Color.white; sr.sortingOrder = 8;
        var collider = root.AddComponent<CircleCollider2D>(); collider.isTrigger = true; collider.radius = .09f;
        var projectile = root.AddComponent<ArenaProjectile>(); projectile.Visual = sr;
        var trailObject = new GameObject("Trail"); trailObject.transform.SetParent(root.transform, false); trailObject.transform.localPosition = new Vector3(-.13f, 0, 0);
        var ps = trailObject.AddComponent<ParticleSystem>();
        var main = ps.main; main.loop = true; main.playOnAwake = false; main.startLifetime = .2f; main.startSpeed = 0; main.startSize = .075f; main.startColor = Color.white; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission; emission.rateOverTime = 32;
        var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = .025f;
        var renderer = trailObject.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = particleMat; renderer.renderMode = ParticleSystemRenderMode.Billboard; renderer.sortingOrder = 7;
        projectile.Trail = ps;
        var path = "Assets/Prefabs/" + name + ".prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject CreateParticlePrefab(string name, Material particleMat, int count, float lifetime, float speed, float size, float radius, bool loop, Color color)
    {
        var path = "Assets/Prefabs/" + name + ".prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;
        var root = new GameObject(name);
        var ps = root.AddComponent<ParticleSystem>();
        var main = ps.main; main.duration = .1f; main.loop = loop; main.playOnAwake = false; main.startLifetime = lifetime; main.startSpeed = speed; main.startSize = size; main.startColor = color; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission; emission.rateOverTime = 0;
        if (!loop) emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
        var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = radius;
        var renderer = root.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = particleMat; renderer.renderMode = ParticleSystemRenderMode.Billboard; renderer.sortingOrder = 9;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    static void BuildMenu()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        MakeCamera(); MakeEventSystem();
        var canvas = MakeCanvas("MainMenuCanvas");
        Panel(canvas.transform, "Background", new Color(.16f,.16f,.16f,1), Vector2.zero, new Vector2(1920,1080), true);
        Text(canvas.transform,"Title","DEFLECT ARENA",78,Vector2.zero,new Vector2(1100,140),new Vector2(0,300));
        var controllerObj = new GameObject("MainMenuController"); var controller=controllerObj.AddComponent<MainMenuController>();
        var ip=InputField(canvas.transform,"Server IP",new Vector2(0,70),new Vector2(600,90)); ip.text="127.0.0.1"; controller.IPInput=ip;
        var host=Button(canvas.transform,"CRIAR SALA (HOST)",new Vector2(0,-70),new Vector2(600,92));
        var join=Button(canvas.transform,"ENTRAR (CLIENTE)",new Vector2(0,-185),new Vector2(600,92));
        UnityEventTools.AddPersistentListener(host.onClick,controller.StartHost);
        UnityEventTools.AddPersistentListener(join.onClick,controller.JoinClient);
        Text(canvas.transform,"Instructions","WASD mover   |   Mouse mirar   |   LMB laser   |   RMB sabre",26,Vector2.zero,new Vector2(1100,60),new Vector2(0,-360));
        EditorSceneManager.SaveScene(scene,MainPath);
    }

    static void BuildArena()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var cam=MakeCamera(); cam.orthographicSize=8.4375f; cam.transform.position=new Vector3(0,0,-10);
        MakeEventSystem();
        var ground=Box("ArenaFloor",Vector2.zero,new Vector2(24,12.5f),new Color(.28f,.28f,.28f,1),false);
        Box("WallTop",new Vector2(0,6.4f),new Vector2(24.7f,.3f),new Color(.72f,.72f,.72f,1),true);
        Box("WallBottom",new Vector2(0,-6.4f),new Vector2(24.7f,.3f),new Color(.72f,.72f,.72f,1),true);
        Box("WallLeft",new Vector2(-12.2f,0),new Vector2(.3f,12.5f),new Color(.72f,.72f,.72f,1),true);
        Box("WallRight",new Vector2(12.2f,0),new Vector2(.3f,12.5f),new Color(.72f,.72f,.72f,1),true);
        Sprite p1Sprite=FindSprite("Assets/Sprites/Player.aseprite"); Sprite p2Sprite=FindSprite("Assets/Sprites/Shooter.aseprite"); Sprite weapon=FindSprite("Assets/Sprites/Armas.aseprite");
        var p1=MakePlayer("P1_Mark",1,new Vector2(-7.5f,0),p1Sprite,weapon,true);
        var p2=MakePlayer("P2_Nativo",2,new Vector2(7.5f,0),p2Sprite,weapon,false);
        var manager=new GameObject("ArenaGameManager").AddComponent<ArenaGameManager>(); manager.P1=p1; manager.P2=p2;
        ConfigureAudio();
        var canvas=MakeCanvas("ArenaHUDCanvas");
        Text(canvas.transform,"NetworkStatus","Aguardando oponente...",28,Vector2.zero,new Vector2(800,56),new Vector2(0,490));
        Text(canvas.transform,"Player1Label","MARK",26,new Vector2(0,1),new Vector2(280,50),new Vector2(220,-56));
        Text(canvas.transform,"Player2Label","NATIVO",26,new Vector2(1,1),new Vector2(280,50),new Vector2(-220,-56));
        var score=Text(canvas.transform,"RoundScore","0  —  0",42,new Vector2(.5f,1),new Vector2(360,62),new Vector2(0,-65));
        var hearts1=MakeHearts(canvas.transform,false); var hearts2=MakeHearts(canvas.transform,true);
        var energyRoot=Panel(canvas.transform,"EnergyBlocks",new Color(.1f,.1f,.1f,1),new Vector2(.5f,1),new Vector2(252,22),false,new Vector2(-185,-25));
        var energyBlocks=new Image[10];for(int i=0;i<energyBlocks.Length;i++){energyBlocks[i]=Panel(energyRoot.transform,"Energy_"+(i+1).ToString("00"),Color.white,new Vector2(0,.5f),new Vector2(21,18),false,new Vector2(14+i*25,11)).GetComponent<Image>();}
        var hudObj=new GameObject("ArenaHUD");var hud=hudObj.AddComponent<ArenaHUD>(); hud.Status=canvas.transform.Find("NetworkStatus").GetComponent<TMP_Text>();hud.Score=score;hud.EnergyBlocks=energyBlocks;hud.P1Hearts=hearts1;hud.P2Hearts=hearts2;
        var panel=Panel(canvas.transform,"MatchEndPanel",new Color(.12f,.12f,.12f,.96f),new Vector2(.5f,.5f),new Vector2(900,560),false); hud.EndPanel=panel;
        var result=Text(panel.transform,"Winner","MARK VENCEU!",58,Vector2.zero,new Vector2(800,110),new Vector2(0,130));hud.Result=result;
        var rematch=Button(panel.transform,"REVANCHE",new Vector2(0,5),new Vector2(500,85)); var menu=Button(panel.transform,"MENU PRINCIPAL",new Vector2(0,-105),new Vector2(500,85));
        UnityEventTools.AddPersistentListener(rematch.onClick,manager.Rematch);UnityEventTools.AddPersistentListener(menu.onClick,manager.GoMenu);
        hud.RematchButton=rematch; panel.SetActive(false);
        EditorSceneManager.SaveScene(scene,ArenaPath);
    }

    static ArenaPlayerController MakePlayer(string name,int index,Vector2 pos,Sprite sprite,Sprite weapon,bool local)
    {
        var go=new GameObject(name);go.transform.position=pos;var sr=go.AddComponent<SpriteRenderer>();sr.sprite=sprite? sprite:fallback;sr.sharedMaterial=spriteMaterial;sr.color=Color.white;sr.sortingOrder=5;
        var collider=go.AddComponent<CircleCollider2D>();collider.radius=.36f;
        var player=go.AddComponent<ArenaPlayerController>();player.PlayerIndex=index;player.Body=sr;player.IsLocal=local;player.InputActions=actions;
        var wg=new GameObject("Weapon");wg.transform.SetParent(go.transform,false);var wr=wg.AddComponent<SpriteRenderer>();wr.sprite=weapon?weapon:(sprite?sprite:fallback);wr.sharedMaterial=spriteMaterial;wr.color=new Color(.75f,.75f,.75f,1);wr.sortingOrder=6;wg.transform.localPosition=new Vector3(.45f,0,0);wg.transform.localScale=new Vector3(.42f,.2f,1);player.Weapon=wg.transform;
        return player;
    }
    static void ConfigureAudio()
    {
        var shotMark=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/TiroPlayer.wav");
        var shotNative=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/TiroInimigos.wav");
        var hitMark=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/HitPlayer.wav");
        var hitNative=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/HitInimigos.wav");
        var overheat=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/SobrecargaAviso.wav");
        var overheatAttempt=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/SobrecargaTiro.wav");
        var ricochetMark=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/RicochetePlayer.wav");
        var ricochetNative=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/RicocheteInimigos.wav");
        var parryMark=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/ParryPlayer.wav");
        var parryNative=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/ParryDukiljef.wav");
        var deathNative=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/MorteInimigos.wav");
        foreach(var p in UnityEngine.Object.FindObjectsByType<ArenaPlayerController>())
        {
            bool mark=p.PlayerIndex==1;
            p.ShotClip=mark?shotMark:shotNative;p.HitClip=mark?hitMark:hitNative;
            p.OverheatClip=overheat;p.OverheatAttemptClip=overheatAttempt;
            p.RicochetClip=mark?ricochetMark:ricochetNative;p.ParryHitClip=mark?parryMark:parryNative;
            p.DeathClip=mark?null:deathNative;
        }
        var music=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Music/Tutorial_Sobrevivente.wav");var audio=new GameObject("ArenaMusic").AddComponent<AudioSource>();audio.clip=music;audio.loop=true;audio.volume=.35f;audio.playOnAwake=true;
    }
    static void ConfigureBuildSettings()
    {
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(MainPath,true),new EditorBuildSettingsScene(ArenaPath,true)};
        EditorBuildSettings.AddConfigObject("com.unity.input.settings.actions",actions,true);
        PlayerSettings.runInBackground=true;
        PlayerSettings.defaultScreenWidth=1920;PlayerSettings.defaultScreenHeight=1080;
    }
    static Camera MakeCamera()
    {
        var g=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener));var c=g.GetComponent<Camera>();c.orthographic=true;c.orthographicSize=8.4375f;c.backgroundColor=new Color(.12f,.12f,.12f,1);c.clearFlags=CameraClearFlags.SolidColor;c.tag="MainCamera";return c;
    }
    static Canvas MakeCanvas(string name)
    {
        var g=new GameObject(name,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));var c=g.GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;
        var s=g.GetComponent<CanvasScaler>();s.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;s.referenceResolution=new Vector2(1920,1080);s.matchWidthOrHeight=.5f;return c;
    }
    static void MakeEventSystem()
    {
        var g=new GameObject("EventSystem",typeof(EventSystem));var m=g.AddComponent<InputSystemUIInputModule>();m.actionsAsset=actions;
        var ui=actions.FindActionMap("UI",true);
        m.point=Ref(ui,"Point");m.leftClick=Ref(ui,"Click");m.scrollWheel=Ref(ui,"ScrollWheel");m.move=Ref(ui,"Move");m.submit=Ref(ui,"Submit");m.cancel=Ref(ui,"Cancel");
    }
    static InputActionReference Ref(InputActionMap map,string name)=>InputActionReference.Create(map.FindAction(name,true));
    static TMP_Text Text(Transform parent,string name,string value,float size,Vector2 anchor,Vector2 dimensions,Vector2 offset)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(parent,false);var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=anchor;r.sizeDelta=dimensions;r.anchoredPosition=offset;
        var t=go.GetComponent<TextMeshProUGUI>();t.text=value;t.font=font;t.fontSize=size;t.alignment=TextAlignmentOptions.Center;t.color=Color.white;t.raycastTarget=false;return t;
    }
    static Button Button(Transform parent,string label,Vector2 pos,Vector2 size)
    {
        var go=new GameObject(label.Replace(' ','_'),typeof(RectTransform),typeof(Image),typeof(Button));go.transform.SetParent(parent,false);var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.sizeDelta=size;r.anchoredPosition=pos;
        go.GetComponent<Image>().color=new Color(.43f,.43f,.43f,1);var b=go.GetComponent<Button>();b.targetGraphic=go.GetComponent<Image>();
        Text(go.transform,"Label",label,30,Vector2.zero,size-new Vector2(20,10),Vector2.zero);return b;
    }
    static TMP_InputField InputField(Transform parent,string placeholder,Vector2 pos,Vector2 size)
    {
        var go=new GameObject("ServerIP",typeof(RectTransform),typeof(Image),typeof(TMP_InputField));go.transform.SetParent(parent,false);var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.sizeDelta=size;r.anchoredPosition=pos;go.GetComponent<Image>().color=new Color(.32f,.32f,.32f,1);
        var text=Text(go.transform,"Text", "127.0.0.1",32,Vector2.zero,size-new Vector2(32,10),Vector2.zero);text.alignment=TextAlignmentOptions.Left;
        var hint=Text(go.transform,"Placeholder",placeholder,26,Vector2.zero,size-new Vector2(32,10),Vector2.zero);hint.color=new Color(.72f,.72f,.72f,1);
        var f=go.GetComponent<TMP_InputField>();f.textComponent=text;f.placeholder=hint;f.targetGraphic=go.GetComponent<Image>();f.text="127.0.0.1";f.characterLimit=64;return f;
    }
    static GameObject Panel(Transform parent,string name,Color color,Vector2 anchor,Vector2 size,bool stretch,Vector2 offset=default)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=anchor;r.sizeDelta=size;r.anchoredPosition=offset;if(stretch){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}go.GetComponent<Image>().color=color;return go;
    }
    static Image[] MakeHearts(Transform canvas,bool right=false)
    {
        var a=right?new Vector2(1,1):new Vector2(0,1);
        var result=new Image[3];for(int i=0;i<3;i++)result[i]=Panel(canvas,$"HP_{(right?"P2":"P1")}_{i}",new Color(.75f,.75f,.75f,1),a,new Vector2(34,34),false,new Vector2((right?-1:1)*(145+i*46),-120)).GetComponent<Image>();return result;
    }
    static GameObject Box(string name,Vector2 pos,Vector2 size,Color color,bool solid)
    {
        var g=new GameObject(name);g.transform.position=pos;g.transform.localScale=new Vector3(size.x,size.y,1);var sr=g.AddComponent<SpriteRenderer>();sr.sprite=fallback;sr.sharedMaterial=spriteMaterial;sr.color=color;sr.sortingOrder=solid?4:-5;if(solid)g.AddComponent<BoxCollider2D>();return g;
    }
    static Sprite FindSprite(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
    }
}
