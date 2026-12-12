using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Orthographic map presentation, baked ribbon mesh, discovery and direction UI.</summary>
public sealed class RoadMapView : MonoBehaviour
{
    private RoadGraph graph;
    private JourneyController journey;
    private GameState game;
    private Camera mapCamera;
    private Transform token;
    private HanseaticDocument document;
    private VisualElement overlay;
    private readonly List<(Button button, Vector2 direction)> arrows = new();
    private readonly List<(Label label, int node)> labels = new();
    private Texture2D discovery;
    private byte[] discoveryPixels;
    private RenderTexture softDiscovery, blurBuffer;
    private Material blurMaterial;
    private bool visibilityDirty = true;
    private readonly List<Object> owned = new();
    private Mesh trailMesh;
    private Button enterCity;
    private CityArrivalView arrival;
    private float revealTimer;
    private Vector2 lastTrail;
    private const int FogWidth = 512, FogHeight = 406;
    public void Initialize(RoadGraph data, JourneyController controller, GameState state)
    {
        graph = data; journey = controller; game = state;
        mapCamera = Camera.main;
        mapCamera.transform.SetParent(null);
        mapCamera.transform.rotation = Quaternion.identity;
        mapCamera.orthographic = true; mapCamera.orthographicSize = .68f;
        mapCamera.nearClipPlane = .01f; mapCamera.farClipPlane = 50;
        mapCamera.clearFlags = CameraClearFlags.SolidColor; mapCamera.backgroundColor = new Color(.05f,.05f,.06f);
        discovery = new Texture2D(FogWidth,FogHeight,TextureFormat.R8,false, true);
        discovery.wrapMode = TextureWrapMode.Clamp; discovery.filterMode = FilterMode.Bilinear; owned.Add(discovery);
        discoveryPixels = new byte[FogWidth * FogHeight];
        softDiscovery=CreateMask("Visibility R8"); blurBuffer=CreateMask("Visibility Blur R8");
        blurMaterial=new Material(Shader.Find("Hidden/Hanseatic/VisibilityBlur")); owned.Add(blurMaterial);
        foreach (int i in game.RevealedMapCells) if (i>=0 && i<discoveryPixels.Length) discoveryPixels[i]=255;
        UploadFog();
        var material = new Material(Resources.Load<Shader>("Hanseatic/Map/MapAtmosphere")); owned.Add(material);
        material.SetTexture("_HanseArt",Resources.Load<Texture2D>("Hanseatic/Map/map"));
        material.SetTexture("_HanseVisibility",softDiscovery);
        material.SetTexture("_HanseClouds",Resources.Load<Texture2D>("Hanseatic/Map/CloudNoise"));
        material.SetTexture("_HansePaper",Resources.Load<Texture2D>("Hanseatic/Map/PaperGrain"));
        
        var mapMesh = new Mesh(); owned.Add(mapMesh);
        mapMesh.vertices = new[] {new Vector3(-4.096f,-3.25f,0),new Vector3(-4.096f,3.25f,0),new Vector3(4.096f,3.25f,0),new Vector3(4.096f,-3.25f,0)};
        mapMesh.uv = new[] {Vector2.zero, Vector2.up, Vector2.one, Vector2.right};
        mapMesh.triangles = new[] {0,1,2,0,2,3}; mapMesh.RecalculateBounds();
        DrawMesh("Map 8.192 x 6.5",mapMesh,material,0);
        // The entire traversable network is a real mesh; its visibility is discovery-driven.
        var roads = new List<List<Vector2>>();
        foreach (var edge in graph.edges) { var points=new List<Vector2>(); foreach(var p in edge.points) points.Add(p.Position); roads.Add(points); }
        var roadMaterial=new Material(Shader.Find("Hanseatic/DiscoveredMap")); roadMaterial.SetTexture("_Discovery",softDiscovery); roadMaterial.mainTexture=Texture2D.whiteTexture; roadMaterial.SetColor("_Tint",new Color(.25f,.12f,.06f)); roadMaterial.SetFloat("_HideUnknown",1); owned.Add(roadMaterial);
        DrawMesh("Road network mesh",Ribbon(roads,.006f),roadMaterial,-.01f);
        // Navigation uses the complete mesh, presentation shows only the traversed trail.
        transform.Find("Road network mesh").GetComponent<MeshRenderer>().enabled=false;
        var trailMaterial=new Material(Shader.Find("Hanseatic/DiscoveredMap")); trailMaterial.SetTexture("_Discovery",softDiscovery); trailMaterial.mainTexture=Texture2D.whiteTexture; trailMaterial.SetColor("_Tint",new Color(1,.62f,.18f)); trailMaterial.SetFloat("_HideUnknown",1); owned.Add(trailMaterial);
        trailMesh=Ribbon(new List<List<Vector2>>{game.MapTrail},.009f);
        DrawMesh("Travelled route",trailMesh,trailMaterial,-.02f);
        var tokenObject=new GameObject("Party token"); tokenObject.transform.SetParent(transform,false); token=tokenObject.transform;
        var sprite=tokenObject.AddComponent<SpriteRenderer>();
        var texture=new Texture2D(32,32); owned.Add(texture);
        var colors=new Color[1024]; for(int y=0;y<32;y++) for(int x=0;x<32;x++) {float d=Vector2.Distance(new Vector2(x,y),new Vector2(15.5f,15.5f)); colors[y*32+x]= d>15?Color.clear:d>11?new Color(1,.74f,.3f):new Color(.1f,.12f,.17f);}
        texture.SetPixels(colors); texture.Apply();
        var tokenSprite=Sprite.Create(texture,new Rect(0,0,32,32),Vector2.one*.5f,600); owned.Add(tokenSprite); sprite.sprite=tokenSprite; sprite.sortingOrder=10;
        document=new HanseaticDocument(transform,"GlobalMap",10);
        document.Root.style.backgroundColor=Color.clear;
        document.Root.pickingMode=PickingMode.Ignore;
        overlay=document.Root.Q("map-overlay"); overlay.pickingMode=PickingMode.Ignore;
        document.Root.Q("map-status").style.display=DisplayStyle.None;
        enterCity = new Button(journey.EnterCity) { text="Войти в город" };
        enterCity.style.position=Position.Absolute; enterCity.style.bottom=85;
        enterCity.style.left=Length.Percent(42); enterCity.style.width=Length.Percent(16);
        enterCity.style.height=44; enterCity.style.fontSize=22;
        document.Root.Add(enterCity);
        foreach(int node in game.VisitedMapCities) AddCity(node);
        arrival=new CityArrivalView(transform,journey);
        lastTrail=journey.Position; Reveal(lastTrail,lastTrail); Follow(lastTrail);
    }
    private void AddCity(int node)
    {
        if(labels.Exists(item=>item.node==node)) return;
        var label=new Label(graph.nodes[node].city); label.AddToClassList("map-city");
        foreach(bool right in new[]{false,true})
        {
            var diamond=new VisualElement {pickingMode=PickingMode.Ignore};
            diamond.style.position=Position.Absolute;diamond.style.top=14;diamond.style.width=10;diamond.style.height=16;
            if(right) diamond.style.right=8;else diamond.style.left=9;
            diamond.style.backgroundImage=new StyleBackground(Resources.Load<Texture2D>("Hanseatic/Map/125-20"));
            label.Add(diamond);
        } overlay.Add(label); labels.Add((label,node));
    }
    public void SetChoices(IReadOnlyList<int> edges,int node)
    {
        foreach(var item in arrows) item.button.RemoveFromHierarchy(); arrows.Clear();
        if(game.VisitedMapCities.Contains(node)) AddCity(node);
        foreach(int id in edges)
        {
            var edge=graph.edges[id]; bool forward=edge.a==node;
            Vector2 origin=graph.nodes[node].Position, direction=Vector2.zero;
            for(int j=forward?1:edge.points.Length-2;j>=0 && j<edge.points.Length;j+=forward?1:-1)
            { direction=edge.points[j].Position-origin; if(direction.magnitude>.04f) break; }
            var button=new Button(()=>journey.Choose(id)){text="",name="ArrowDirection"}; button.AddToClassList("map-arrow"); button.style.backgroundImage=new StyleBackground(Resources.Load<Texture2D>("Hanseatic/Map/125-26"));
            button.style.backgroundImage=StyleKeyword.None;
            var glow=new VisualElement {pickingMode=PickingMode.Ignore}; glow.AddToClassList("arrow-glow");
            glow.style.backgroundImage=new StyleBackground(Resources.Load<Texture2D>("Hanseatic/Map/ArrowGlow")); button.Add(glow);
            var arrowArt=new VisualElement {pickingMode=PickingMode.Ignore}; arrowArt.AddToClassList("arrow-art");
            arrowArt.style.backgroundImage=new StyleBackground(Resources.Load<Texture2D>("Hanseatic/Map/125-26")); button.Add(arrowArt);
            button.style.rotate=new Rotate(new Angle(180-Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg));
            overlay.Add(button); arrows.Add((button,direction.normalized));
        }
        document.Root.Q<Label>("map-status").text=string.IsNullOrEmpty(graph.nodes[node].city)?"Выберите направление":graph.nodes[node].city;
        enterCity.style.display=DisplayStyle.None;
        if(journey.CanEnterCity) arrival.Open(graph.nodes[node].city, journey.EnterCity);
    }
    public void Follow(Vector2 position)
    {
        token.position=new Vector3(position.x,position.y,-.05f);
        var target=new Vector3(Mathf.Clamp(position.x,-3.6f,3.6f),Mathf.Clamp(position.y,-2.65f,2.65f),-10);
        mapCamera.transform.position=Vector3.Lerp(mapCamera.transform.position,target,1-Mathf.Exp(-8*Time.unscaledDeltaTime));
        var center=PanelPoint(position);
        foreach(var item in arrows) {var p=center+new Vector2(item.direction.x,-item.direction.y)*85; item.button.style.left=p.x-29; item.button.style.top=p.y-22; item.button.SetEnabled(!journey.IsPaused);}
        foreach(var item in labels) {var p=PanelPoint(graph.nodes[item.node].Position); item.label.style.left=p.x-159.5f; item.label.style.top=p.y+24;}
        revealTimer+=Time.deltaTime; if(revealTimer>.1f) {revealTimer=0; UploadFog();}
    }
    private Vector2 PanelPoint(Vector2 p)
    {
        Vector3 screen=mapCamera.WorldToViewportPoint(p);
        return new Vector2(screen.x*overlay.resolvedStyle.width,(1-screen.y)*overlay.resolvedStyle.height);
    }
    public void Reveal(Vector2 from,Vector2 to)
    {
        int cx=Mathf.RoundToInt((to.x/8.192f+.5f)*FogWidth),cy=Mathf.RoundToInt((to.y/6.5f+.5f)*FogHeight);
        const int radius=12;
        for(int y=Mathf.Max(0,cy-radius);y<=Mathf.Min(FogHeight-1,cy+radius);y++)
        for(int x=Mathf.Max(0,cx-radius);x<=Mathf.Min(FogWidth-1,cx+radius);x++)
        {if((x-cx)*(x-cx)+(y-cy)*(y-cy)>radius*radius) continue; int i=y*FogWidth+x; if(game.RevealedMapCells.Add(i)) { discoveryPixels[i]=255; visibilityDirty=true; }}
        if(game.MapTrail.Count==0 || Vector2.Distance(lastTrail,to)>.008f)
        {game.MapTrail.Add(to);lastTrail=to; var updated=Ribbon(new List<List<Vector2>>{game.MapTrail},.009f); trailMesh.Clear(); trailMesh.vertices=updated.vertices;trailMesh.uv=updated.uv;trailMesh.triangles=updated.triangles;trailMesh.RecalculateBounds();Destroy(updated);}
    }
    private RenderTexture CreateMask(string name)
    {
        var mask=new RenderTexture(FogWidth,FogHeight,0,RenderTextureFormat.R8,RenderTextureReadWrite.Linear)
        {name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        mask.Create(); owned.Add(mask); return mask;
    }
    private void UploadFog()
    {
        if(!visibilityDirty) return;
        discovery.LoadRawTextureData(discoveryPixels); discovery.Apply(false);
        blurMaterial.SetVector("_Direction",new Vector4(1,0,0,0));
        Graphics.Blit(discovery,blurBuffer,blurMaterial);
        blurMaterial.SetVector("_Direction",new Vector4(0,1,0,0));
        Graphics.Blit(blurBuffer,softDiscovery,blurMaterial);
        visibilityDirty=false;
    }
    private void DrawMesh(string name,Mesh mesh,Material material,float z)
    {
        var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(transform,false);go.transform.localPosition=new Vector3(0,0,z);
        go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=material;owned.Add(mesh);
    }
    private static Mesh Ribbon(List<List<Vector2>> paths,float width)
    {
        var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
        foreach(var path in paths) for(int i=1;i<path.Count;i++)
        {
            Vector2 a=path[i-1],b=path[i],d=(b-a).normalized;Vector2 n=new Vector2(-d.y,d.x)*width*.5f;
            int k=vertices.Count;foreach(var p in new[]{a+n,b+n,b-n,a-n}) {vertices.Add(p);uv.Add(new Vector2(p.x/8.192f+.5f,p.y/6.5f+.5f));}
            triangles.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
        }
        var mesh=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return mesh;
    }
    private void OnDestroy(){arrival?.Dispose();document?.Dispose();foreach(var item in owned) if(item!=null) { if(item is RenderTexture rt) rt.Release(); Destroy(item); }}
}
