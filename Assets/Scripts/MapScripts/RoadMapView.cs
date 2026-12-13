using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Orthographic map presentation, discovery and direction UI.</summary>
public sealed class RoadMapView : MonoBehaviour
{
    private const int FogWidth = 512;
    private const int FogHeight = 406;
    private const int RevealRadius = 12;

    private readonly List<DirectionArrow> arrows = new();
    private readonly Dictionary<int, Label> labels = new();
    private readonly List<Object> owned = new();
    private RoadGraph graph;
    private JourneyController journey;
    private GameState game;
    private Camera mapCamera;
    private Transform token;
    private HanseaticDocument document;
    private VisualElement overlay;
    private Texture2D discovery;
    private byte[] discoveryPixels;
    private RenderTexture softDiscovery;
    private RenderTexture blurBuffer;
    private Material blurMaterial;
    private Material trailMaterial;
    private StyleBackground arrowArt;
    private StyleBackground arrowGlow;
    private StyleBackground cityDiamond;
    private CityArrivalView arrival;
    private int visibleArrowCount;
    private Vector2Int lastRevealCell = new(-1, -1);
    private bool visibilityDirty = true;
    private float revealTimer;

    public void Initialize(RoadGraph data, JourneyController controller, GameState state)
    {
        graph = data;
        journey = controller;
        game = state;
        mapCamera = Camera.main;
        mapCamera.transform.SetParent(null);
        mapCamera.transform.rotation = Quaternion.identity;
        mapCamera.orthographic = true;
        mapCamera.orthographicSize = .68f;
        mapCamera.nearClipPlane = .01f;
        mapCamera.farClipPlane = 50;
        mapCamera.clearFlags = CameraClearFlags.SolidColor;
        mapCamera.backgroundColor = new Color(.05f, .05f, .06f);

        discovery = new Texture2D(FogWidth, FogHeight, TextureFormat.R8, false, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        owned.Add(discovery);
        discoveryPixels = new byte[FogWidth * FogHeight];
        softDiscovery = CreateMask("Visibility R8");
        blurBuffer = CreateMask("Visibility Blur R8");
        blurMaterial = new Material(Shader.Find("Hidden/Hanseatic/VisibilityBlur"));
        owned.Add(blurMaterial);
        foreach (int i in game.RevealedMapCells)
            discoveryPixels[i] = 255;
        UploadFog();

        var material = new Material(Resources.Load<Shader>("Hanseatic/Map/MapAtmosphere"));
        owned.Add(material);
        material.SetTexture("_HanseArt", Resources.Load<Texture2D>("Hanseatic/Map/map"));
        material.SetTexture("_HanseVisibility", softDiscovery);
        material.SetTexture("_HanseClouds", Resources.Load<Texture2D>("Hanseatic/Map/CloudNoise"));
        material.SetTexture("_HansePaper", Resources.Load<Texture2D>("Hanseatic/Map/PaperGrain"));

        var mapMesh = new Mesh();
        owned.Add(mapMesh);
        mapMesh.vertices = new Vector3[]
        {
            MapCoordinates.ToWorld(Vector2.zero), MapCoordinates.ToWorld(Vector2.up),
            MapCoordinates.ToWorld(Vector2.one), MapCoordinates.ToWorld(Vector2.right)
        };
        mapMesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
        mapMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mapMesh.RecalculateBounds();
        AttachMesh("Map 8.192 x 6.5", mapMesh, material, 0);

        trailMaterial = new Material(Shader.Find("Hanseatic/DiscoveredMap"));
        trailMaterial.SetTexture("_Discovery", softDiscovery);
        trailMaterial.mainTexture = Texture2D.whiteTexture;
        trailMaterial.SetColor("_Tint", new Color(1, .62f, .18f));
        trailMaterial.SetFloat("_HideUnknown", 1);
        owned.Add(trailMaterial);
        foreach (Mesh chunk in game.Trail.Chunks)
            AttachTrailChunk(chunk);

        CreateToken();
        document = new HanseaticDocument(transform, "GlobalMap", 10);
        document.Root.style.backgroundColor = Color.clear;
        document.Root.pickingMode = PickingMode.Ignore;
        overlay = document.Root.Q("map-overlay");
        overlay.pickingMode = PickingMode.Ignore;
        overlay.RegisterCallback<GeometryChangedEvent>(_ => UpdateAnchors());
        overlay.schedule.Execute(UpdateAnchors).Every(16);

        arrowArt = new StyleBackground(Resources.Load<Texture2D>("Hanseatic/Map/125-26"));
        arrowGlow = new StyleBackground(Resources.Load<Texture2D>("Hanseatic/Map/ArrowGlow"));
        cityDiamond = new StyleBackground(Resources.Load<Texture2D>("Hanseatic/Map/125-20"));

        foreach (int node in game.VisitedMapCities)
            AddCity(node);

        arrival = new CityArrivalView(transform, journey);
        Reveal(journey.Position);
        Follow(journey.Position);
    }

    private void CreateToken()
    {
        var tokenObject = new GameObject("Party token");
        tokenObject.transform.SetParent(transform, false);
        token = tokenObject.transform;
        var renderer = tokenObject.AddComponent<SpriteRenderer>();
        var texture = new Texture2D(32, 32);
        owned.Add(texture);

        var colors = new Color[1024];
        for (int y = 0; y < 32; y++)
        for (int x = 0; x < 32; x++)
        {
            float distance = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f));
            colors[y * 32 + x] = distance > 15 ? Color.clear
                : distance > 11 ? new Color(1, .74f, .3f) : new Color(.1f, .12f, .17f);
        }

        texture.SetPixels(colors);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, 32, 32), Vector2.one * .5f, 600);
        owned.Add(sprite);
        renderer.sprite = sprite;
        renderer.sortingOrder = 10;
    }

    private void AddCity(int node)
    {
        if (labels.ContainsKey(node)) return;

        var label = new Label(graph.nodes[node].CityName);
        label.AddToClassList("map-city");
        label.Add(CreateDiamond(false));
        label.Add(CreateDiamond(true));
        overlay.Add(label);
        labels.Add(node, label);
    }

    private VisualElement CreateDiamond(bool right)
    {
        var diamond = new VisualElement { pickingMode = PickingMode.Ignore };
        diamond.style.position = Position.Absolute;
        diamond.style.top = 14;
        diamond.style.width = 10;
        diamond.style.height = 16;
        if (right) diamond.style.right = 8;
        else diamond.style.left = 9;
        diamond.style.backgroundImage = cityDiamond;
        return diamond;
    }

    public void SetChoices(IReadOnlyList<int> edges, int node, bool showArrival = false)
    {
        if (game.VisitedMapCities.Contains(node)) AddCity(node);

        for (int i = 0; i < edges.Count; i++)
        {
            if (i == arrows.Count)
            {
                var arrow = new DirectionArrow(journey, arrowArt, arrowGlow);
                overlay.Add(arrow.Button);
                arrows.Add(arrow);
            }

            int edgeId = edges[i];
            arrows[i].Bind(edgeId, GetDirection(graph.edges[edgeId], node));
        }

        for (int i = edges.Count; i < visibleArrowCount; i++)
            arrows[i].Hide();

        visibleArrowCount = edges.Count;
        if (showArrival && journey.CanEnterCity) arrival.Open();
    }

    private Vector2 GetDirection(RoadEdge edge, int node)
    {
        bool forward = edge.a == node;
        Vector2 origin = graph.nodes[node].Position;
        Vector2 direction = Vector2.zero;
        for (int i = forward ? 1 : edge.points.Length - 2; i >= 0 && i < edge.points.Length; i += forward ? 1 : -1)
        {
            direction = edge.points[i].Position - origin;
            if (direction.sqrMagnitude > .04f * .04f) break;
        }

        return direction.normalized;
    }

    public void Follow(Vector2 position)
    {
        token.position = new Vector3(position.x, position.y, -.05f);
        var target = new Vector3(Mathf.Clamp(position.x, -3.6f, 3.6f), Mathf.Clamp(position.y, -2.65f, 2.65f), -10);
        mapCamera.transform.position = Vector3.Lerp(mapCamera.transform.position, target, 1 - Mathf.Exp(-8 * Time.unscaledDeltaTime));

        UpdateAnchors();

        revealTimer += Time.deltaTime;
        if (revealTimer <= .1f) return;
        revealTimer = 0;
        UploadFog();
    }

    private void LateUpdate()
    {
        if (journey != null && token != null) Follow(journey.Position);
    }

    private void UpdateAnchors()
    {
        if (overlay?.panel == null || token == null || mapCamera == null ||
            !float.IsFinite(overlay.layout.width) || !float.IsFinite(overlay.layout.height) ||
            overlay.layout.width <= 0 || overlay.layout.height <= 0) return;

        if (visibleArrowCount > 0)
        {
            Vector2 center = PanelPoint(token.position);
            for (int i = 0; i < visibleArrowCount; i++)
                arrows[i].Place(center, !journey.IsPaused);
        }

        foreach (var item in labels)
        {
            Vector2 p = PanelPoint(graph.nodes[item.Key].Position);
            item.Value.style.left = p.x - 159.5f;
            item.Value.style.top = p.y + 24;
        }

    }

    private Vector2 PanelPoint(Vector2 p)
    {
        Vector2 panelPoint = RuntimePanelUtils.CameraTransformWorldToPanel(overlay.panel, p, mapCamera);
        return overlay.WorldToLocal(panelPoint);
    }

    public void Reveal(Vector2 position)
    {
        RevealFog(position);
        AppendTrail(position);
    }

    public void CommitTrailPosition(Vector2 position)
    {
        RevealFog(position);
        AppendTrail(position, force: true);
    }

    private void AppendTrail(Vector2 position, bool force = false)
    {
        Mesh chunk = game.Trail.Append(position, force);
        if (chunk != null) AttachTrailChunk(chunk);
    }

    private void AttachTrailChunk(Mesh chunk) => AttachMesh(chunk.name, chunk, trailMaterial, -.02f);

    private void RevealFog(Vector2 position)
    {
        Vector2 uv = MapCoordinates.ToNormalized(position);
        var cell = new Vector2Int(Mathf.RoundToInt(uv.x * FogWidth), Mathf.RoundToInt(uv.y * FogHeight));
        if (lastRevealCell == cell) return;
        lastRevealCell = cell;

        for (int y = Mathf.Max(0, cell.y - RevealRadius); y <= Mathf.Min(FogHeight - 1, cell.y + RevealRadius); y++)
        for (int x = Mathf.Max(0, cell.x - RevealRadius); x <= Mathf.Min(FogWidth - 1, cell.x + RevealRadius); x++)
        {
            int dx = x - cell.x;
            int dy = y - cell.y;
            if (dx * dx + dy * dy > RevealRadius * RevealRadius) continue;

            int i = y * FogWidth + x;
            if (!game.RevealedMapCells.Add(i)) continue;
            discoveryPixels[i] = 255;
            visibilityDirty = true;
        }
    }

    private RenderTexture CreateMask(string name)
    {
        var mask = new RenderTexture(FogWidth, FogHeight, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)
        {
            name = name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        mask.Create();
        owned.Add(mask);
        return mask;
    }

    private void UploadFog()
    {
        if (!visibilityDirty) return;
        discovery.LoadRawTextureData(discoveryPixels);
        discovery.Apply(false);
        blurMaterial.SetVector("_Direction", new Vector4(1, 0, 0, 0));
        Graphics.Blit(discovery, blurBuffer, blurMaterial);
        blurMaterial.SetVector("_Direction", new Vector4(0, 1, 0, 0));
        Graphics.Blit(blurBuffer, softDiscovery, blurMaterial);
        visibilityDirty = false;
    }

    private void AttachMesh(string name, Mesh mesh, Material material, float z)
    {
        var child = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        child.transform.SetParent(transform, false);
        child.transform.localPosition = new Vector3(0, 0, z);
        child.GetComponent<MeshFilter>().sharedMesh = mesh;
        child.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private void OnDestroy()
    {
        arrival?.Dispose();
        document?.Dispose();
        foreach (Object item in owned)
        {
            if (item is RenderTexture mask) mask.Release();
            Destroy(item);
        }
    }

    private sealed class DirectionArrow
    {
        private readonly JourneyController journey;
        private int edgeId;
        private Vector2 direction;

        public Button Button { get; }

        public DirectionArrow(JourneyController journey, StyleBackground art, StyleBackground glow)
        {
            this.journey = journey;
            Button = new Button(Choose) { name = "ArrowDirection" };
            Button.AddToClassList("map-arrow");
            Button.Add(CreateArt("arrow-glow", glow));
            Button.Add(CreateArt("arrow-art", art));
        }

        public void Bind(int edge, Vector2 direction)
        {
            edgeId = edge;
            this.direction = direction;
            Button.style.rotate = new Rotate(new Angle(180 - Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
            Button.style.display = DisplayStyle.Flex;
        }

        public void Hide() => Button.style.display = DisplayStyle.None;

        public void Place(Vector2 center, bool enabled)
        {
            Vector2 p = center + new Vector2(direction.x, -direction.y) * 85;
            Button.style.left = p.x - 29;
            Button.style.top = p.y - 22;
            if (Button.enabledSelf != enabled) Button.SetEnabled(enabled);
        }

        private void Choose() => journey.Choose(edgeId);

        private static VisualElement CreateArt(string className, StyleBackground background)
        {
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList(className);
            art.style.backgroundImage = background;
            return art;
        }
    }
}
