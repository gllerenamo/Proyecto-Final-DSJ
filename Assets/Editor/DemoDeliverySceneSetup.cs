using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class DemoDeliverySceneSetup
{
    public static string Apply()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("Hay escenas abiertas con cambios sin guardar.");

        try
        {
            var menu = Open("MainMenu");
            ConfigureMenu(menu);
            Save(menu);
            ConfigureLevel("Nivel1", new Vector2(-4.5f, -8.25f), "Punto_Picanteria",
                "Acércate a los perros y usa Espacio para tocar la bocina.");
            ConfigureLevel("Nivel2", new Vector2(-10.5f, 13f), "Punto_CasaChacra",
                "En el círculo, mantén E para ver la trayectoria y suéltala para lanzar.", "Lanzamiento_01_Campina");
            ConfigureLevel("Nivel3", new Vector2(21.8f, -18.65f), "Punto_PuestoFrutas",
                "Observa al grupo de peatones y pulsa F cerca de la caja para cambiar la ruta.");
            return "Menú y tres niveles guardados";
        }
        finally
        {
            EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
    }

    private static void ConfigureMenu(Scene scene)
    {
        var menu = Find(scene, "UI_MainMenu").GetComponent<MainMenuUI>();
        var card = (RectTransform)Find(scene, "Card");
        var play = (RectTransform)card.Find("Button_Jugar");
        var quit = (RectTransform)card.Find("Button_Salir");
        card.sizeDelta = new Vector2(842f, 340f);
        SetRect(play, 0f, 103f, 460f, 84f);
        SetRect(quit, 0f, -111f, 210f, 55f);
        quit.GetComponentInChildren<TMP_Text>().fontSize = 30f;

        var title = card.Find("Titulo_Demo")?.gameObject ??
            UnityEngine.Object.Instantiate(quit.GetChild(0).gameObject, card);
        title.name = "Titulo_Demo";
        var titleRect = (RectTransform)title.transform;
        titleRect.anchorMin = titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        SetRect(titleRect, 0f, 34f, 520f, 34f);
        var titleText = title.GetComponent<TMP_Text>();
        titleText.text = "MODO DEMO";
        titleText.fontSize = 27f;
        titleText.color = new Color(1f, 0.82f, 0.58f);
        titleText.raycastTarget = false;

        string[] names = { "Centro Histórico", "Yanahuara", "Mercado San Camilo" };
        var settings = new SerializedObject(menu);
        var buttons = settings.FindProperty("demoLevels");
        buttons.arraySize = names.Length;
        for (int i = 0; i < names.Length; i++)
        {
            string key = "Button_Demo" + (i + 1);
            var entry = card.Find(key)?.gameObject ?? UnityEngine.Object.Instantiate(quit.gameObject, card);
            entry.name = key;
            SetRect((RectTransform)entry.transform, (i - 1) * 265f, -20f, 247f, 59f);
            var label = entry.GetComponentInChildren<TMP_Text>();
            label.text = names[i];
            label.fontSize = 23f;
            label.raycastTarget = false;
            var item = buttons.GetArrayElementAtIndex(i);
            item.FindPropertyRelative("button").objectReferenceValue = entry.GetComponent<Button>();
            item.FindPropertyRelative("scene").stringValue = "Nivel" + (i + 1);
        }
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureLevel(string level, Vector2 position, string destination, string hint, string launch = null)
    {
        var scene = Open(level);
        var manager = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<LevelManager>())
            .Single();
        var target = Find(scene, destination);
        var player = Find(scene, "Player_Car");
        var playerSize = player.GetComponent<BoxCollider2D>().size;
        Physics2D.SyncTransforms();
        var obstacle = Physics2D.OverlapBox(position, playerSize, 0f, LayerMask.GetMask("Obstaculo"));
        if (obstacle != null)
            throw new InvalidOperationException(level + " posición inicial bloqueada por " + obstacle.name);
        if (Vector2.Distance(position, target.position) <= manager.GetComponent<OrderManager>().DeliveryRadius)
            throw new InvalidOperationException(level + " el pedido se completaría en el punto inicial.");

        var gameplay = Find(scene, "--- Gameplay ---");
        var spawn = gameplay.Find("InicioDemo")?.gameObject;
        if (spawn == null)
        {
            spawn = new GameObject("InicioDemo");
            SceneManager.MoveGameObjectToScene(spawn, scene);
            spawn.transform.SetParent(gameplay, false);
        }
        spawn.transform.position = position;
        var settings = new SerializedObject(manager);
        settings.FindProperty("demoSpawn").objectReferenceValue = spawn.transform;
        settings.FindProperty("demoDestination").objectReferenceValue = target;
        settings.FindProperty("demoHint").stringValue = hint;
        if (launch != null)
            settings.FindProperty("demoMarker").objectReferenceValue = MakeLaunchMarker(Find(scene, launch));
        settings.ApplyModifiedPropertiesWithoutUndo();
        Save(scene);
    }

    private static GameObject MakeLaunchMarker(Transform zone)
    {
        var existing = zone.Find("CirculoLanzamientoDemo");
        if (existing != null) return existing.gameObject;
        var indicator = new GameObject("CirculoLanzamientoDemo");
        SceneManager.MoveGameObjectToScene(indicator, zone.gameObject.scene);
        indicator.transform.SetParent(zone, false);
        var line = indicator.AddComponent<LineRenderer>();
        line.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/UI/LineaPrediccion.mat");
        line.useWorldSpace = false;
        line.loop = true;
        line.startWidth = line.endWidth = 0.065f;
        line.startColor = line.endColor = new Color(1f, 0.8f, 0.33f, 0.95f);
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sortingOrder = 7;
        line.positionCount = 48;
        float radius = zone.GetComponent<LaunchZoneGizmo>().ZoneRadius;
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = i * 2f * Mathf.PI / line.positionCount;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
        }
        indicator.SetActive(false);
        return indicator;
    }

    private static Scene Open(string name) => EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity");

    private static void Save(Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("No se guardó " + scene.name);
    }

    private static Transform Find(Scene scene, string name) => scene.GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<Transform>(true)).Single(item => item.name == name);

    private static void SetRect(RectTransform target, float x, float y, float width, float height)
    {
        target.anchoredPosition = new Vector2(x, y);
        target.sizeDelta = new Vector2(width, height);
    }
}
