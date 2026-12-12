using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class JourneyController : MonoBehaviour
{
    [SerializeField, Min(.01f)] private float speed = .12f;
    [SerializeField, Min(.1f)] private float encounterDistance = .7f;
    [SerializeField] private EventDefinition[] encounters = Array.Empty<EventDefinition>();
    private RoadGraph graph;
    private RoadMapView view;
    private EventController events;
    private GameState game;
    private RoadEdge active;
    private int pointIndex;
    private bool reverse;
    private Vector2 position;
    private readonly List<int> choices = new();
    public JourneyControllerState State { get; private set; }
    public bool IsPaused { get; set; }
    public bool IsUiBlocked { get; set; }
    public string LocationName => graph == null ? "" : graph.nodes[game.MapNode].CityName;
    public Vector2 Position => position;
    public int ChoiceCount => choices.Count;
    public bool CanEnterCity => State == JourneyControllerState.StoppedAtLocation;

    public void EnterCity()
    {
        if (!CanEnterCity || IsPaused || IsUiBlocked || !string.IsNullOrEmpty(game.CurrentCityName)) return;

        MapCity city = graph.nodes[game.MapNode].City;
        game.EnterMapCity(city.HubName, city.Location);
        SceneManager.LoadScene("CityScene");
    }
    private void Start()
    {
        game = GameState.Instance;
        if (game == null) { State = JourneyControllerState.Error; Debug.LogError("Global map requires GameState."); return; }
        if (!game.IsNewGameInitialized) game.StartNewGame();
        graph = RoadGraph.Load();
        if (game.MapNode < 0 || game.MapNode >= graph.nodes.Length)
            game.MapNode = graph.StartNode;
        events = FindAnyObjectByType<EventController>();
        bool returningFromCity = !string.IsNullOrEmpty(game.CurrentCityName);
        game.ClearCityEntry();
        view = gameObject.AddComponent<RoadMapView>();
        position = graph.nodes[game.MapNode].Position;
        view.Initialize(graph, this, game);
        StopAtNode(showArrival: !returningFromCity);
    }
    public void ContinueAfterEvent() { if (State == JourneyControllerState.StoppedAtEvent) State = JourneyControllerState.Moving; }
    public void Choose(int edgeIndex)
    {
        if (IsPaused || IsUiBlocked || (State != JourneyControllerState.Waiting && State != JourneyControllerState.StoppedAtLocation) || !choices.Contains(edgeIndex)) return;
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
            position = Vector2.MoveTowards(position, target, moved);
            view.Reveal(position);
            budget -= moved;
            game.RecordTravelDistance(moved);
            if (distance <= moved + .000001f)
            {
                pointIndex += reverse ? -1 : 1;
                if (pointIndex < 0 || pointIndex >= active.points.Length)
                {
                    game.MapNode = reverse ? active.a : active.b; StopAtNode();
                }
            }
            if (State == JourneyControllerState.Moving && game.TryConsumeEncounterDistance(encounterDistance))
                TryEncounter();
        }
    }
    private void TryEncounter()
    {
        if (events == null) return;
        var available = Array.FindAll(encounters, e => e != null && (!e.IsOneShot || !game.HasCompletedEvent(e.EventId)));
        if (available.Length == 0) return;
        State = JourneyControllerState.StoppedAtEvent;
        events.OpenStandaloneEvent(available[UnityEngine.Random.Range(0, available.Length)], ContinueAfterEvent, startWithDialogue: false);
        if (!events.IsEventOpen) State = JourneyControllerState.Moving;
    }
    private void StopAtNode(bool showArrival = true)
    {
        RoadNode node = graph.nodes[game.MapNode];
        position = node.Position;
        view.CommitTrailPosition(position);
        if (node.isBalticExit)
        {
            State = JourneyControllerState.Finished;
            game.CompleteJourney();
            SceneManager.LoadScene("EndScene");
            return;
        }

        bool isCity = node.City != null;
        if (isCity) game.VisitedMapCities.Add(game.MapNode);
        choices.Clear();
        for (int i = 0; i < graph.edges.Length; i++)
            if (graph.edges[i].a == game.MapNode || graph.edges[i].b == game.MapNode) choices.Add(i);
        State = isCity ? JourneyControllerState.StoppedAtLocation : JourneyControllerState.Waiting;
        if (!isCity && choices.Count == 2 && active != null)
        {
            int next = choices.Find(i => graph.edges[i] != active);
            Choose(next);
            return;
        }
        view.SetChoices(choices, game.MapNode, showArrival);
    }
}
public enum JourneyControllerState { Initializing, Waiting, Moving, StoppedAtLocation, StoppedAtEvent, Finished, Error }
