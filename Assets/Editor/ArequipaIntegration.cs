using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Integración del Avance 2 (rol de Alejandro): conecta el lanzamiento de Paolo
// (ProjectileLauncher/Projectile) y las rutas (WaypointFollower) con los niveles.
// Es idempotente: se puede volver a ejecutar sobre escenas ya integradas.
public static class ArequipaIntegration
{
    const string Gen = "Assets/Art/Generated/";
    const string Prefabs = "Assets/Prefabs/";
    const string DeliveryTag = "DeliveryZone";

    struct LevelSetup
    {
        public string scene, targetName, targetLabel, targetIcon;
        public float combiSpeed, combiDelay;
    }

    static readonly LevelSetup[] Levels =
    {
        new LevelSetup { scene = "Nivel1", targetName = "Punto_CasaYanahuara", targetLabel = "Casa en Yanahuara", targetIcon = "zona_casa", combiSpeed = 3f, combiDelay = 4f },
        new LevelSetup { scene = "Nivel2", targetName = "Punto_CasaChacra", targetLabel = "Casa de Chacra (solo lanzando)", targetIcon = "zona_casa", combiSpeed = 3.5f, combiDelay = 1f },
        new LevelSetup { scene = "Nivel3", targetName = "Punto_PuestoFrutas", targetLabel = "Puesto de Frutas San Camilo", targetIcon = "zona_tienda", combiSpeed = 4f, combiDelay = 1f },
    };

    static Sprite Spr(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(Gen + n + ".png");

    [MenuItem("Arequipa/Integrar mecánicas en niveles")]
    public static void IntegrateAll()
    {
        EnsureTag(DeliveryTag);
        SetupDeliveryPointPrefab();
        var projectile = BuildProjectilePrefab();
        SetupPlayerPrefab(projectile);
        var combi = BuildRouteCombiPrefab();
        SetupHudPrefab();

        foreach (var level in Levels) IntegrateScene(level, combi);
        AssetDatabase.SaveAssets();
        Debug.Log("[Arequipa] Mecánicas de lanzamiento y rutas integradas en " + Levels.Length + " niveles");
    }

    static void EnsureTag(string tag)
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var tags = tm.FindProperty("tags");
        for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == tag) return;
        tags.InsertArrayElementAtIndex(tags.arraySize);
        tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
        tm.ApplyModifiedProperties();
    }

    // El Projectile de Paolo reconoce la zona de entrega por tag + collider.
    static void SetupDeliveryPointPrefab()
    {
        string path = Prefabs + "PuntoEntrega.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        root.tag = DeliveryTag;
        var col = root.GetComponent<CircleCollider2D>();
        if (col == null) col = root.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 1.5f / root.transform.localScale.x; // = radio de entrega del OrderManager
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static Rigidbody2D BuildProjectilePrefab()
    {
        var go = new GameObject("Pedido_Proyectil");
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Spr("paquete_pedido"); sr.sortingOrder = 9;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic; rb.useFullKinematicContacts = true; rb.gravityScale = 0f;
        var col = go.AddComponent<CircleCollider2D>(); col.isTrigger = true; col.radius = 0.35f;
        go.AddComponent<Projectile>();
        var shadow = new GameObject("Sombra"); shadow.transform.SetParent(go.transform, false);
        var ssr = shadow.AddComponent<SpriteRenderer>(); ssr.sprite = Spr("sombra"); ssr.sortingOrder = 4;
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Prefabs + "Pedido_Proyectil.prefab");
        Object.DestroyImmediate(go);
        return prefab.GetComponent<Rigidbody2D>();
    }

    static void SetupPlayerPrefab(Rigidbody2D projectile)
    {
        string path = Prefabs + "Player_Car.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        var old = root.transform.Find("Lanzador");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var launcherGo = new GameObject("Lanzador");
        launcherGo.transform.SetParent(root.transform, false);
        var launcher = launcherGo.AddComponent<ProjectileLauncher>();
        launcher.projectilePrefab = projectile;
        launcher.gravity = 9.81f;
        launcher.launchAngle = 45f;
        launcher.predictionResolution = 30;

        var line = launcherGo.GetComponent<LineRenderer>();
        line.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/UI/LineaPrediccion.mat");
        line.textureMode = LineTextureMode.Tile;
        line.widthMultiplier = 0.16f;
        line.numCapVertices = 2;
        line.useWorldSpace = true;
        line.sortingOrder = 9;
        line.positionCount = 0;

        var aim = new GameObject("Mira");
        aim.transform.SetParent(launcherGo.transform, false);
        var asr = aim.AddComponent<SpriteRenderer>(); asr.sprite = Spr("mira_lanzamiento"); asr.sortingOrder = 8;

        var thrower = launcherGo.AddComponent<PackageThrowController>();
        var so = new SerializedObject(thrower);
        so.FindProperty("aimMarker").objectReferenceValue = asr;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static GameObject BuildRouteCombiPrefab()
    {
        var go = new GameObject("CombiRuta");
        go.layer = LayerMask.NameToLayer("Obstaculo");
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Spr("combi"); sr.sortingOrder = 5;
        var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic;
        go.AddComponent<BoxCollider2D>().size = new Vector2(1.9f, 0.85f);
        go.AddComponent<WaypointFollower>();
        go.AddComponent<RouteVehicle>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Prefabs + "CombiRuta.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static void SetupHudPrefab()
    {
        string path = Prefabs + "HUD_Canvas.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        var old = root.transform.Find("ThrowPrompt");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var prompt = new GameObject("ThrowPrompt", typeof(RectTransform));
        var rt = (RectTransform)prompt.transform;
        rt.SetParent(root.transform, false);
        // Encima del panel final para que este lo tape
        rt.SetSiblingIndex(root.transform.Find("EndPanel").GetSiblingIndex());
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0, 110); rt.sizeDelta = new Vector2(900, 76);
        var img = prompt.AddComponent<Image>();
        img.sprite = Spr("ui_panel_sillar"); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 2.5f;
        img.color = new Color(1f, 0.85f, 0.6f); img.raycastTarget = false;
        var cg = prompt.AddComponent<CanvasGroup>(); cg.alpha = 0f; cg.blocksRaycasts = false;
        var textGo = new GameObject("Text", typeof(RectTransform));
        var trt = (RectTransform)textGo.transform; trt.SetParent(rt, false);
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        var text = textGo.AddComponent<TextMeshProUGUI>();
        text.text = "Zona de lanzamiento: mantén <b>E</b> para lanzar el pedido";
        text.fontSize = 32; text.alignment = TextAlignmentOptions.Center; text.color = new Color(0.16f, 0.10f, 0.05f);
        text.raycastTarget = false;

        var so = new SerializedObject(root.GetComponent<HUDController>());
        so.FindProperty("throwPrompt").objectReferenceValue = cg;
        so.FindProperty("throwPromptText").objectReferenceValue = text;
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static void IntegrateScene(LevelSetup level, GameObject combiPrefab)
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + level.scene + ".unity", OpenSceneMode.Single);
        var om = Object.FindFirstObjectByType<OrderManager>();
        var points = GameObject.Find("PuntosEntrega").transform;

        // Zona de lanzamiento: anillo visible y su objetivo pasa a ser un punto de entrega más.
        foreach (var zone in Object.FindObjectsByType<LaunchZoneGizmo>(FindObjectsSortMode.None))
        {
            if (zone.transform.Find("Anillo") == null)
            {
                var ring = new GameObject("Anillo");
                ring.transform.SetParent(zone.transform, false);
                var rsr = ring.AddComponent<SpriteRenderer>(); rsr.sprite = Spr("zona_lanzamiento"); rsr.sortingOrder = 1;
            }

            var point = points.Find(level.targetName);
            if (point == null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "PuntoEntrega.prefab"));
                go.name = level.targetName;
                go.transform.SetParent(points);
                go.transform.position = zone.Target.position;
                go.GetComponent<SpriteRenderer>().sprite = Spr(level.targetIcon);
                var mk = go.GetComponent<DeliveryZoneMarker>(); mk.zoneName = level.targetLabel;
                var mso = new SerializedObject(mk); mso.FindProperty("icon").objectReferenceValue = Spr(level.targetIcon); mso.ApplyModifiedPropertiesWithoutUndo();
                point = go.transform;

                var oldTarget = zone.Target;
                var zso = new SerializedObject(zone); zso.FindProperty("target").objectReferenceValue = point; zso.ApplyModifiedPropertiesWithoutUndo();
                if (oldTarget != null && oldTarget.GetComponent<DeliveryZoneMarker>() == null) Object.DestroyImmediate(oldTarget.gameObject);
            }

            var oso = new SerializedObject(om);
            var arr = oso.FindProperty("possibleDestinations");
            var current = Enumerable.Range(0, arr.arraySize).Select(i => arr.GetArrayElementAtIndex(i).objectReferenceValue).ToList();
            if (!current.Contains(point))
            {
                arr.arraySize++;
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = point;
                oso.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // Combi que recorre la ruta del nivel con WaypointFollower.
        foreach (var route in Object.FindObjectsByType<WaypointRouteGizmo>(FindObjectsSortMode.None))
        {
            string name = "Combi_" + route.name;
            var existing = route.transform.parent.Find(name);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var wps = new List<Transform>();
            foreach (Transform t in route.transform) wps.Add(t);
            var combi = (GameObject)PrefabUtility.InstantiatePrefab(combiPrefab);
            combi.name = name;
            combi.transform.SetParent(route.transform.parent);
            combi.transform.position = wps[0].position;

            var follower = combi.GetComponent<WaypointFollower>();
            var fso = new SerializedObject(follower);
            var arr = fso.FindProperty("waypoints"); arr.arraySize = wps.Count;
            for (int i = 0; i < wps.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = wps[i];
            fso.FindProperty("mode").enumValueIndex = route.Mode switch
            {
                WaypointRouteGizmo.RouteMode.Lineal => (int)WaypointFollower.PathMode.Lineal,
                WaypointRouteGizmo.RouteMode.IdaVuelta => (int)WaypointFollower.PathMode.IdaYVuelta,
                _ => (int)WaypointFollower.PathMode.Ciclico,
            };
            fso.FindProperty("moveSpeed").floatValue = level.combiSpeed;
            fso.FindProperty("arrivalThreshold").floatValue = 0.15f;
            fso.ApplyModifiedPropertiesWithoutUndo();
            var vso = new SerializedObject(combi.GetComponent<RouteVehicle>());
            vso.FindProperty("startDelay").floatValue = level.combiDelay;
            vso.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
