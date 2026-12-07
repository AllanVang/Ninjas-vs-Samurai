using UnityEngine;

[DisallowMultipleComponent]
public class HealthBar : MonoBehaviour
{
    [Header("Size")]
    [Tooltip("Width in tiles. 0 = automatic: the building's width, or 0.9 tiles for units.")]
    [SerializeField, Min(0f)] private float barWidth = 0f;

    [SerializeField, Min(0.02f)] private float barHeight = 0.12f;

    [Tooltip("Thickness of the dark outline. 0 = no outline.")]
    [SerializeField, Min(0f)] private float borderThickness = 0.03f;

    [Header("Position")]
    [Tooltip("Gap between the bottom of the object and the bar, in tiles.")]
    [SerializeField] private float gapBelow = 0.08f;

    [Tooltip("Extra nudge in tiles. Use this to fine tune where the bar sits.")]
    [SerializeField] private Vector2 extraOffset = Vector2.zero;

    [Header("Colors")]
    [SerializeField] private Color healthColor = new Color(0.2f, 0.85f, 0.25f, 1f);
    [SerializeField] private Color lostColor = new Color(0.85f, 0.15f, 0.15f, 1f);
    [SerializeField] private Color borderColor = new Color(0f, 0f, 0f, 0.9f);

    [Header("Behavior")]
    [Tooltip("Hide the bar while the object is at full health.")]
    [SerializeField] private bool hideWhenFull = false;

    [Tooltip("How fast the green part shrinks, as a fraction of the full bar per second. 0 = instant.")]
    [SerializeField, Min(0f)] private float shrinkSpeed = 2.5f;

    [Tooltip("Draw the bar on the top sorting layer in the project, so nothing can cover it.")]
    [SerializeField] private bool drawOnTopLayer = true;

    [Tooltip("Optional. Type the exact name of a sorting layer to use instead.")]
    [SerializeField] private string sortingLayerName = "";

    [Tooltip("Order within the layer. Raise this if something is still drawn over the bar.")]
    [SerializeField] private int sortingOrderOffset = 50;

    private static Sprite barSprite;

    private UnitCombatStats unitStats;
    private BaseBuilding building;

    private Transform root;
    private SpriteRenderer fill;
    private float width;
    private float displayed = 1f;

    private void Awake()
    {
        unitStats = GetComponent<UnitCombatStats>();
        building = GetComponent<BaseBuilding>();

        if (unitStats == null && building == null)
        {
            Debug.LogWarning(name + ": HealthBar needs a UnitCombatStats or BaseBuilding on the same object.");
            enabled = false;
            return;
        }

        BuildBar();
    }

    private void BuildBar()
    {
        CalculateAnchor(out Vector2 anchor, out float autoWidth);

        width = barWidth > 0f ? barWidth : autoWidth;

        int layerId = 0;
        int order = 0;

        Renderer reference = GetComponentInChildren<Renderer>();

        if (reference != null)
        {
            layerId = reference.sortingLayerID;
            order = reference.sortingOrder;
        }

        if (!string.IsNullOrEmpty(sortingLayerName))
        {
            layerId = SortingLayer.NameToID(sortingLayerName);
            order = 0;
        }
        else if (drawOnTopLayer)
        {
            SortingLayer[] layers = SortingLayer.layers;

            if (layers.Length > 0)
                layerId = layers[layers.Length - 1].id;

            order = 0;
        }

        GameObject rootObject = new GameObject("HealthBar");
        root = rootObject.transform;
        root.SetParent(transform, false);

        root.localPosition = new Vector3(
            anchor.x - width * 0.5f + extraOffset.x,
            anchor.y - gapBelow - barHeight * 0.5f + extraOffset.y,
            0f
        );

        int baseOrder = order + sortingOrderOffset;

        if (borderThickness > 0f)
        {
            SpriteRenderer border = CreatePart("Border", borderColor, layerId, baseOrder);
            border.transform.localPosition = new Vector3(-borderThickness, 0f, 0f);
            border.transform.localScale = new Vector3(
                width + borderThickness * 2f,
                barHeight + borderThickness * 2f,
                1f
            );
        }

        SpriteRenderer lost = CreatePart("Lost", lostColor, layerId, baseOrder + 1);
        lost.transform.localScale = new Vector3(width, barHeight, 1f);

        fill = CreatePart("Health", healthColor, layerId, baseOrder + 2);
        fill.transform.localScale = new Vector3(width, barHeight, 1f);
    }

    private SpriteRenderer CreatePart(string partName, Color color, int layerId, int order)
    {
        GameObject part = new GameObject(partName);
        part.transform.SetParent(root, false);

        SpriteRenderer sprite = part.AddComponent<SpriteRenderer>();
        sprite.sprite = GetBarSprite();
        sprite.color = color;
        sprite.sortingLayerID = layerId;
        sprite.sortingOrder = order;

        return sprite;
    }

    private void CalculateAnchor(out Vector2 anchor, out float autoWidth)
    {
        anchor = Vector2.zero;
        autoWidth = 0.9f;

        BoxCollider2D box = GetComponent<BoxCollider2D>();

        if (box != null)
        {
            anchor = new Vector2(box.offset.x, box.offset.y - box.size.y * 0.5f);

            if (building != null)
                autoWidth = box.size.x;

            return;
        }

        SpriteRenderer sprite = GetComponentInChildren<SpriteRenderer>();

        if (sprite != null && sprite.sprite != null)
        {
            Bounds bounds = sprite.sprite.bounds;

            Vector3 bottom = sprite.transform.TransformPoint(
                new Vector3(bounds.center.x, bounds.min.y, 0f));

            Vector3 local = transform.InverseTransformPoint(bottom);
            anchor = new Vector2(local.x, local.y);
        }
    }

    private static Sprite GetBarSprite()
    {
        if (barSprite != null)
            return barSprite;

        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, Color.white);
        texture.filterMode = FilterMode.Point;
        texture.Apply();

        barSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, 1f, 1f),
            new Vector2(0f, 0.5f),
            1f
        );

        return barSprite;
    }

    private float ReadHealth(out bool isDead)
    {
        if (unitStats != null)
        {
            isDead = unitStats.IsDead;

            return unitStats.MaxHealth > 0f
                ? Mathf.Clamp01(unitStats.CurrentHealth / unitStats.MaxHealth)
                : 0f;
        }

        isDead = building.IsDead;
        return Mathf.Clamp01(building.HealthPercent);
    }

    private void LateUpdate()
    {
        if (root == null)
            return;

        float target = ReadHealth(out bool isDead);

        if (shrinkSpeed > 0f)
            displayed = Mathf.MoveTowards(displayed, target, shrinkSpeed * Time.deltaTime);
        else
            displayed = target;

        bool show = !isDead && !(hideWhenFull && target >= 0.999f && displayed >= 0.999f);

        if (root.gameObject.activeSelf != show)
            root.gameObject.SetActive(show);

        if (!show)
            return;

        fill.transform.localScale = new Vector3(width * displayed, barHeight, 1f);
    }
}