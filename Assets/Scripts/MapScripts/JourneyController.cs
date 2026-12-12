using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class JourneyController : MonoBehaviour
{
    [SerializeField, Min(.01f)] private float speed = .12f;
    [SerializeField, Min(.1f)] private float encounterDistance = .7f;
    private RoadGraph graph;
    private RoadMapView view;
    private EventController events;
    private GameState game;
    private RoadEdge active;
    private int pointIndex;
    private bool reverse;
    private float distanceSinceEvent, dayDistance;
    private Vector2 position;
    private readonly List<int> choices = new();
    private readonly List<EventDefinition> encounters = new();
    public JourneyControllerState State { get; private set; }
    public bool IsPaused { get; set; }
    public bool IsUiBlocked { get; set; }
    public string LocationName => graph == null ? "" : graph.nodes[game.MapNode].city;
    public Vector2 Position => position;
    public int ChoiceCount => choices.Count;
    public bool CanEnterCity => State == JourneyControllerState.StoppedAtLocation && TryCity(LocationName, out _);
    public void EnterCity()
    {
        if (!CanEnterCity || IsPaused || !TryCity(LocationName, out LocationId location)) return;
        game.SetCurrentLocation(location);
        UnityEngine.SceneManagement.SceneManager.LoadScene("CityScene");
    }
    private static bool TryCity(string name, out LocationId location)
    {
        location = name switch { "Орешек" => LocationId.Oreshek, "Ладога" => LocationId.Ladoga,
            "Новгород" => LocationId.Novgorod, "Торжок" => LocationId.Torzhok, _ => LocationId.NevaMouth };
        return location != LocationId.NevaMouth;
    }
    private void Start()
    {
        game = GameState.Instance;
        if (game == null) { State = JourneyControllerState.Error; Debug.LogError("Global map requires GameState."); return; }
        if (!game.IsNewGameInitialized) game.StartNewGame();
        graph = JsonUtility.FromJson<RoadGraph>(Resources.Load<TextAsset>("Hanseatic/Map/RoadGraph").text);
        if (game.MapNode < 0 || game.MapNode >= graph.nodes.Length)
            game.MapNode = Array.FindIndex(graph.nodes, n => n.city == "Орешек");
        events = FindAnyObjectByType<EventController>();
        if (game.Route != null)
            foreach (JourneyStep step in game.Route.Steps)
                if (step.Event != null && !encounters.Contains(step.Event)) encounters.Add(step.Event);
        view = gameObject.AddComponent<RoadMapView>();
        position = graph.nodes[game.MapNode].Position;
        view.Initialize(graph, this, game);
        StopAtNode();
    }
    public void ContinueAfterEvent() { if (State == JourneyControllerState.StoppedAtEvent) State = JourneyControllerState.Moving; }
    public void Choose(int edgeIndex)
    {
        if (IsPaused || IsUiBlocked || State == JourneyControllerState.Moving || State == JourneyControllerState.StoppedAtEvent || !choices.Contains(edgeIndex)) return;
        active = graph.edges[edgeIndex]; reverse = active.b == game.MapNode;
        pointIndex = reverse ? active.points.Length - 2 : 1;
        choices.Clear(); State = JourneyControllerState.Moving;
        view.SetChoices(choices, game.MapNode);
    }
    private void Update()
    {
        if (view == null) return;
        view.Follow(position);
        if (IsPaused || IsUiBlocked || State != JourneyControllerState.Moving || (events != null && events.IsEventOpen)) return;
        float budget = speed * Time.deltaTime;
        while (budget > 0 && State == JourneyControllerState.Moving)
        {
            Vector2 target = active.points[pointIndex].Position;
            float distance = Vector2.Distance(position, target), moved = Mathf.Min(budget, distance);
            Vector2 previous = position;
            position = Vector2.MoveTowards(position, target, moved);
            view.Reveal(previous, position); budget -= moved;
            distanceSinceEvent += moved; dayDistance += moved;
            if (dayDistance >= .5f) { dayDistance -= .5f; game.AddDays(1); }
            if (distance <= moved + .000001f)
            {
                pointIndex += reverse ? -1 : 1;
                if (pointIndex < 0 || pointIndex >= active.points.Length)
                {
                    game.MapNode = reverse ? active.a : active.b; StopAtNode();
                }
            }
            if (State == JourneyControllerState.Moving && distanceSinceEvent >= encounterDistance)
            { distanceSinceEvent = 0; TryEncounter(); }
        }
    }
    private void TryEncounter()
    {
        if (events == null) return;
        var available = encounters.FindAll(e => !e.IsOneShot || !game.HasCompletedEvent(e.EventId));
        if (available.Count == 0) return;
        State = JourneyControllerState.StoppedAtEvent;
        events.OpenStandaloneEvent(available[UnityEngine.Random.Range(0, available.Count)], ContinueAfterEvent, startWithDialogue: false);
        if (!events.IsEventOpen) State = JourneyControllerState.Moving;
    }
    private void StopAtNode()
    {
        RoadNode node = graph.nodes[game.MapNode]; position = node.Position;
        if (TryCity(node.city, out LocationId location) && (active != null || !game.VisitedMapCities.Contains(game.MapNode)))
            game.RegisterMapCityVisit(location);
        if (!string.IsNullOrEmpty(node.city)) game.VisitedMapCities.Add(game.MapNode);
        choices.Clear();
        for (int i = 0; i < graph.edges.Length; i++)
            if (graph.edges[i].a == game.MapNode || graph.edges[i].b == game.MapNode) choices.Add(i);
        State = string.IsNullOrEmpty(node.city) ? JourneyControllerState.Waiting : JourneyControllerState.StoppedAtLocation;
        if (string.IsNullOrEmpty(node.city) && choices.Count == 2 && active != null)
        {
            int next = choices.Find(i => graph.edges[i] != active);
            Choose(next);
            return;
        }
        view.SetChoices(choices, game.MapNode);
    }
}
public enum JourneyControllerState { Initializing, Waiting, Moving, StoppedAtLocation, StoppedAtEvent, Finished, Error }
[Serializable] public sealed class RoadGraph { public RoadNode[] nodes; public RoadEdge[] edges; }
[Serializable] public sealed class RoadNode
{
    public float x, y;
    public string city;
    public Vector2 Position => new((x - .5f) * 8.192f, (y - .5f) * 6.5f);
}
[Serializable] public sealed class RoadEdge { public int a, b; public RoadPoint[] points; }
[Serializable] public sealed class RoadPoint
{
    public float x, y;
    public Vector2 Position => new((x - .5f) * 8.192f, (y - .5f) * 6.5f);
}
