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

public static class DeflectArenaSetup
{
    const string SceneDir = "Assets/Scenes";
    const string MainPath = SceneDir + "/MainMenu.unity";
    const string ArenaPath = SceneDir + "/ArenaScene.unity";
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
        var manager=new GameObject("ArenaGameManager").AddComponent<ArenaGameManager>(); manager.P1=p1; manager.P2=p2; manager.Bounds=new Rect(-12,-6.25f,24,12.5f);
        ConfigureAudio();
        var canvas=MakeCanvas("ArenaHUDCanvas");
        Text(canvas.transform,"NetworkStatus","Aguardando oponente...",28,Vector2.zero,new Vector2(800,56),new Vector2(0,490));
        Text(canvas.transform,"Player1Label","MARK",26,new Vector2(0,1),new Vector2(280,50),new Vector2(220,-56));
        Text(canvas.transform,"Player2Label","NATIVO",26,new Vector2(1,1),new Vector2(280,50),new Vector2(-220,-56));
        var score=Text(canvas.transform,"RoundScore","0  —  0",42,new Vector2(.5f,1),new Vector2(360,62),new Vector2(0,-65));
        var hearts1=MakeHearts(canvas.transform,false); var hearts2=MakeHearts(canvas.transform,true);
        var energyBack=Panel(canvas.transform,"EnergyBarBackground",new Color(.1f,.1f,.1f,1),new Vector2(.5f,0),new Vector2(460,38),false,new Vector2(0,70));
        var energy=Panel(energyBack.transform,"EnergyFill",Color.white,Vector2.zero,new Vector2(450,28),false); var eimg=energy.GetComponent<Image>(); eimg.type=Image.Type.Filled;eimg.fillMethod=Image.FillMethod.Horizontal;
        var hudObj=new GameObject("ArenaHUD");var hud=hudObj.AddComponent<ArenaHUD>(); hud.Status=canvas.transform.Find("NetworkStatus").GetComponent<TMP_Text>();hud.Score=score;hud.EnergyFill=eimg;hud.P1Hearts=hearts1;hud.P2Hearts=hearts2;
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
        var shot=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/TiroPlayer.wav");
        var hit=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/HitPlayer.wav");
        var sabre=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/ParryPlayer.wav");
        var overheat=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/SobrecargaAviso.wav");
        foreach(var p in UnityEngine.Object.FindObjectsOfType<ArenaPlayerController>()){p.ShotClip=shot;p.HitClip=hit;p.SabreClip=sabre;p.OverheatClip=overheat;}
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
