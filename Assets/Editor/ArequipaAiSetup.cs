using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ArequipaAiSetup
{
    private const string Prefabs = "Assets/Prefabs/";
    private const string Generated = "Assets/Art/Generated/";

    public static GameObject PlaceMarketCourier(Scene scene)
    {
        Transform gameplay = Gameplay(scene);
        var existing = gameplay.Find("RepartidorMercado");
        if (existing != null) return existing.gameObject;

        var group = Child("RepartidorMercado", gameplay);
        Transform courierObject = Child("Repartidor", group);
        courierObject.position = new Vector2(20.75f, -16.75f);
        Transform destination = Child("PuestoDestino", group);
        destination.position = new Vector2(27.25f, -16.75f);

        var pedestrian = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Peaton.prefab");
        var character = courierObject.gameObject.AddComponent<SpriteRenderer>();
        character.sprite = pedestrian.GetComponent<SpriteRenderer>().sprite;
        character.color = new Color(0.63f, 0.94f, 1f);
        character.sortingOrder = 6;
        var package = AssetDatabase.LoadAssetAtPath<Sprite>(Generated + "paquete_pedido.png");
        var bag = Child("Pedido", courierObject);
        bag.localPosition = new Vector2(0.2f, -0.08f);
        MakeSprite(bag, package, 0.34f, 7);

        var courier = courierObject.gameObject.AddComponent<MarketPathfinder>();
        var agent = new SerializedObject(courier);
        agent.FindProperty("destination").objectReferenceValue = destination;
        agent.FindProperty("gridOrigin").vector2Value = new Vector2(20.75f, -20.25f);
        agent.FindProperty("gridSize").vector2IntValue = new Vector2Int(15, 9);
        agent.FindProperty("obstacles").intValue = LayerMask.GetMask("Obstaculo");
        agent.FindProperty("routeLine").objectReferenceValue = MakeLine(courierObject, "RutaCalculada",
            new Color(0.27f, 0.87f, 0.96f, 0.8f), 0.065f, 4);
        agent.FindProperty("statusLabel").objectReferenceValue = MakeLabel(courierObject, "Estado", "A* · En reparto", 0.55f);
        agent.ApplyModifiedPropertiesWithoutUndo();

        Transform crateObject = Child("CajaMovible", group);
        crateObject.position = new Vector2(23.75f, -17.75f);
        crateObject.gameObject.layer = LayerMask.NameToLayer("Obstaculo");
        crateObject.gameObject.AddComponent<BoxCollider2D>().size = new Vector2(0.86f, 0.78f);
        MakeSprite(Child("Caja", crateObject), package, 0.94f, 6);
        var crate = new SerializedObject(crateObject.gameObject.AddComponent<MarketCrate>());
        crate.FindProperty("courier").objectReferenceValue = courier;
        crate.FindProperty("alternatePosition").vector2Value = new Vector2(23.75f, -16.75f);
        var prompt = MakeLabel(crateObject, "Interacción", "F · Mover caja", -0.65f);
        prompt.enabled = false;
        crate.FindProperty("prompt").objectReferenceValue = prompt;
        crate.ApplyModifiedPropertiesWithoutUndo();

        Undo.RegisterCreatedObjectUndo(group.gameObject, "Agregar repartidor del mercado");
        EditorSceneManager.MarkSceneDirty(scene);
        return group.gameObject;
    }

    private static Transform Gameplay(Scene scene)
    {
        var root = Array.Find(scene.GetRootGameObjects(), candidate => candidate.name == "--- Gameplay ---");
        if (root == null) throw new InvalidOperationException("Falta la jerarquía de gameplay del nivel.");
        return root.transform;
    }

    private static Transform Child(string name, Transform parent)
    {
        var child = new GameObject(name);
        SceneManager.MoveGameObjectToScene(child, parent.gameObject.scene);
        child.transform.SetParent(parent, false);
        return child.transform;
    }

    private static void MakeSprite(Transform target, Sprite sprite, float width, int sortingOrder)
    {
        var renderer = target.gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = sortingOrder;
        target.localScale = Vector3.one * (width / sprite.bounds.size.x);
    }

    private static LineRenderer MakeLine(Transform parent, string name, Color color, float width, int order)
    {
        var line = Child(name, parent).gameObject.AddComponent<LineRenderer>();
        line.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/UI/LineaPrediccion.mat");
        line.positionCount = 0;
        line.useWorldSpace = true;
        line.startWidth = line.endWidth = width;
        line.startColor = line.endColor = color;
        line.numCapVertices = 4;
        line.numCornerVertices = 2;
        line.sortingOrder = order;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    private static TextMeshPro MakeLabel(Transform parent, string name, string text, float y)
    {
        var label = Child(name, parent).gameObject.AddComponent<TextMeshPro>();
        label.transform.localPosition = new Vector2(0f, y);
        label.rectTransform.sizeDelta = new Vector2(4.5f, 0.5f);
        label.text = text;
        label.fontSize = 2.5f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.sortingOrder = 12;
        label.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Outline.mat");
        return label;
    }
}
