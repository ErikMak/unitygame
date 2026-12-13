using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

public static class MapAnchorAudit
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static object Field(object o,string name) { if(o==null)throw new Exception("Missing object for "+name); var f=o.GetType().GetField(name,Flags); if(f==null)throw new Exception("Missing field "+o.GetType().FullName+"."+name+" members="+string.Join(",",Array.ConvertAll(o.GetType().GetFields(Flags),x=>x.Name))); return f.GetValue(o); }
    [MenuItem("Hanseatic/Global Map/Test UI Anchors")]
    public static async void Run()
    {
        var gvType=typeof(Editor).Assembly.GetType("UnityEditor.GameView");
        var gv=EditorWindow.GetWindow(gvType);
        var selected=gvType.GetProperty("selectedSizeIndex",Flags);
        int original=(int)selected.GetValue(gv);
        var sizesType=typeof(Editor).Assembly.GetType("UnityEditor.GameViewSizes");
        var sizes=sizesType.GetProperty("instance",BindingFlags.Static|BindingFlags.Public|BindingFlags.FlattenHierarchy).GetValue(null);
        var group=sizesType.GetMethod("GetGroup").Invoke(sizes,new object[]{0});
        int builtins=(int)group.GetType().GetMethod("GetBuiltinCount").Invoke(group,null);
        int custom=(int)group.GetType().GetMethod("GetCustomCount").Invoke(group,null);
        int added=0;
        var reports=new List<string>();
        bool background=Application.runInBackground;
        try
        {
            if(!Application.isPlaying)throw new Exception("Run in MapScene Play mode");
            Application.runInBackground=true; gv.Focus();
            UnityEngine.SceneManagement.SceneManager.LoadScene("MapScene");
            await Task.Delay(1500);
            var view=GameObject.Find("Systems").GetComponent<RoadMapView>();
            var overlay=(VisualElement)Field(view,"overlay");var cam=(Camera)Field(view,"mapCamera");
            var token=(Transform)Field(view,"token");var journey=UnityEngine.Object.FindAnyObjectByType<JourneyController>();journey.IsPaused=true;
            var sizeType=typeof(Editor).Assembly.GetType("UnityEditor.GameViewSize");
            var enumType=typeof(Editor).Assembly.GetType("UnityEditor.GameViewSizeType");
            foreach(var dimensions in new[]{new Vector2Int(1920,1080),new Vector2Int(1280,720),new Vector2Int(1600,1200),new Vector2Int(2560,1080),new Vector2Int(1920,1080)})
            {
                var size=Activator.CreateInstance(sizeType,Flags,null,new object[]{Enum.ToObject(enumType,1),dimensions.x,dimensions.y,"Anchor audit"},null);
                group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});
                selected.SetValue(gv,builtins+custom+added++);gv.Repaint();
                await Task.Delay(1300);
                Check(view,overlay,cam,token,dimensions,reports);
                // Recreate UIDocument's live visual root, as happens across panel lifecycle changes.
                var doc=overlay.GetFirstAncestorOfType<TemplateContainer>();
                foreach(var ui in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include))
                    if(ui.name.Contains("GlobalMap")){ui.enabled=false;ui.enabled=true;break;}
                await Task.Delay(400);
                Check(view,overlay,cam,token,dimensions,reports);
            }
            var zoom=Field(gv,"m_ZoomArea");
            var scale=zoom.GetType().GetProperty("scale",Flags);
            Vector2 originalScale=(Vector2)scale.GetValue(zoom);
            try
            {
                foreach(float factor in new[]{.89f,1f,1.25f})
                {
                    zoom.GetType().GetField("m_Scale",Flags).SetValue(zoom,Vector2.one*factor);gv.Repaint();await Task.Delay(400);
                    var size=new Vector2Int(Screen.width,Screen.height);
                    Check(view,overlay,cam,token,size,reports);
                    reports.Add("Game View zoom="+scale.GetValue(zoom));
                }
            }
            finally {zoom.GetType().GetField("m_Scale",Flags).SetValue(zoom,originalScale);}
            foreach(var ui in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include))
                if(ui.name.Contains("CityArrival"))ui.rootVisualElement.style.display=DisplayStyle.None;
            System.IO.Directory.CreateDirectory("Temp/GlobalMapChecks");
            System.IO.File.WriteAllLines("Temp/GlobalMapChecks/anchor-audit.txt",reports);
            Debug.Log("MAP_ANCHORS_PASS: "+string.Join("; ",reports));
        }
        catch(Exception ex){Debug.LogError("MAP_ANCHORS_FAIL: "+ex);}
        finally
        {
            Application.runInBackground=background;
            selected.SetValue(gv,original);
            for(int i=added-1;i>=0;i--)group.GetType().GetMethod("RemoveCustomSize").Invoke(group,new object[]{custom+i});
            gv.Repaint();
        }
    }
    static void Check(RoadMapView view,VisualElement overlay,Camera cam,Transform token,Vector2Int dims,List<string> reports)
    {
        if(Screen.width!=dims.x || Screen.height!=dims.y)throw new Exception($"Expected {dims}, got {Screen.width}x{Screen.height}");
        if(overlay.layout.height<=0)throw new Exception("Collapsed overlay");
        var labels=(IDictionary)Field(view,"labels");
        var graph=(RoadGraph)Field(view,"graph");
        float maxError=0;
        foreach(DictionaryEntry item in labels)
        {
            var label=(Label)item.Value;var world=graph.nodes[(int)item.Key].Position;
            var screen=cam.WorldToScreenPoint(world);
            var expected=RuntimePanelUtils.ScreenToPanel(overlay.panel,new Vector2(screen.x,Screen.height-screen.y));
            var actual=overlay.LocalToWorld(new Vector2(label.resolvedStyle.left+159.5f,label.resolvedStyle.top-24));
            maxError=Mathf.Max(maxError,Vector2.Distance(actual,expected));
        }
        var arrows=(IList)Field(view,"arrows");int count=(int)Field(view,"visibleArrowCount");
        var tokenScreen=cam.WorldToScreenPoint(token.position);
        var anchor=RuntimePanelUtils.ScreenToPanel(overlay.panel,new Vector2(tokenScreen.x,Screen.height-tokenScreen.y));
        for(int i=0;i<count;i++)
        {
            var arrow=arrows[i];var button=(Button)arrow.GetType().GetProperty("Button",Flags).GetValue(arrow);
            var direction=(Vector2)Field(arrow,"direction");
            var recovered=overlay.LocalToWorld(new Vector2(button.resolvedStyle.left+29-direction.x*85,button.resolvedStyle.top+22+direction.y*85));
            maxError=Mathf.Max(maxError,Vector2.Distance(recovered,anchor));
        }
        if(maxError>1)throw new Exception($"Anchor error {maxError} at {dims}");
        reports.Add($"{dims.x}x{dims.y}: overlay={overlay.layout.size}, maxError={maxError:F3} panel units, arrows={count}");
    }
}





