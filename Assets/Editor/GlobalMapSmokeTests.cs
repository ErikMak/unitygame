using System;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

public static class GlobalMapSmokeTests
{
    [MenuItem("Hanseatic/Global Map/Run Smoke Tests")]
    public static async void Run()
    {
        var j=UnityEngine.Object.FindAnyObjectByType<JourneyController>();
        try
        {
            if(!Application.isPlaying || j==null) throw new Exception("Run in MapScene Play mode");
            if(j.State!=JourneyControllerState.StoppedAtLocation || j.ChoiceCount<1) throw new Exception("Initial city/directions missing");
            var g=JsonUtility.FromJson<RoadGraph>(Resources.Load<TextAsset>("Hanseatic/Map/RoadGraph").text);
            var state=GameState.Instance;
            int start=state.MapNode;
            int edge=Array.FindIndex(g.edges,e=>e.a==start || e.b==start);
            j.Choose(edge);
            if(j.State!=JourneyControllerState.Moving) throw new Exception("Direction did not start traversal");
            j.IsPaused=true; Vector2 p=j.Position;
            await Task.Delay(350);
            if(Vector2.Distance(p,j.Position)>.00001f) throw new Exception("Pause changed position");
            j.IsPaused=false;
            await Task.Delay(1000);
            if(Vector2.Distance(p,j.Position)<.01f) throw new Exception("Token did not move");
            if(state.MapTrail.Count<2 || state.RevealedMapCells.Count==0) throw new Exception("Trail/discovery missing");
            typeof(JourneyController).GetMethod("TryEncounter",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(j,null);
            var events=UnityEngine.Object.FindAnyObjectByType<EventController>();
            if(events!=null && events.IsEventOpen)
            {
                p=j.Position;await Task.Delay(350);
                if(j.State!=JourneyControllerState.StoppedAtEvent || Vector2.Distance(p,j.Position)>.00001f) throw new Exception("Encounter did not pause traversal");
                var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
                var definition=(EventDefinition)typeof(EventController).GetField("activeEvent",flags).GetValue(events);
                var choice=definition.Choices.Find(c=>c.IsAvailable && c.RequiredGold<=state.Gold && c.RequiredItem==null && c.Effect.RemoveAnyCargoQuantity==0 && c.Effect.GoldDelta>=-state.Gold);
                if(choice==null) throw new Exception("No affordable test choice");
                events.SelectChoice(choice);
                typeof(EventController).GetMethod("OnContinuePressed",flags).Invoke(events,null);
                if(events.IsEventOpen || j.State!=JourneyControllerState.Moving) throw new Exception("Encounter did not resume edge");
                Debug.Log("GLOBAL_MAP_TESTS_PASS: initial city, direction, movement, pause, discovery, trail, encounter interruption and resume");
            }
            else throw new Exception("No encounter opened");
        }
        catch(Exception e){Debug.LogError("GLOBAL_MAP_TESTS_FAIL: "+e);}
        finally {if(j!=null) j.IsPaused=false;}
    }
}
