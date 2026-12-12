using System;
using System.Collections.Generic;
using UnityEngine;

internal static class MapCoordinates
{
    private static readonly Vector2 Size = new(8.192f, 6.5f);
    private static readonly Vector2 Center = new(.5f, .5f);

    public static Vector2 ToWorld(Vector2 uv) => (uv - Center) * Size;
    public static Vector2 ToNormalized(Vector2 position) => position / Size + Center;
}

[Serializable]
public sealed class RoadGraph
{
    private static RoadGraph cached;

    public RoadNode[] nodes;
    public RoadEdge[] edges;
    public int StartNode { get; private set; }

    public static RoadGraph Load()
    {
        if (cached != null) return cached;

        var graph = JsonUtility.FromJson<RoadGraph>(Resources.Load<TextAsset>("Hanseatic/Map/RoadGraph").text);
        var catalog = JsonUtility.FromJson<CityCatalog>(Resources.Load<TextAsset>("Hanseatic/Map/Cities").text);
        var cities = new Dictionary<string, MapCity>(catalog.cities.Length, StringComparer.Ordinal);
        foreach (MapCity city in catalog.cities)
            cities.Add(city.id, city);

        graph.StartNode = -1;
        for (int i = 0; i < graph.nodes.Length; i++)
        {
            RoadNode node = graph.nodes[i];
            if (string.IsNullOrEmpty(node.cityId)) continue;

            node.BindCity(cities[node.cityId]);
            if (node.cityId == catalog.startCityId) graph.StartNode = i;
        }
        if (graph.StartNode < 0) throw new InvalidOperationException("The map has no starting city.");

        return cached = graph;
    }
}

[Serializable]
internal sealed class CityCatalog
{
    public string startCityId;
    public MapCity[] cities;
}

[Serializable]
public sealed class MapCity
{
    public string id;
    public string name;
    public string hubName;
    public string locationId;
    public float x;
    public float y;

    public string HubName => string.IsNullOrEmpty(hubName) ? name : hubName;
    public LocationId Location => Enum.TryParse(locationId, out LocationId location) ? location : LocationId.OtherCity;
    public Vector2 Position => MapCoordinates.ToWorld(new Vector2(x, y));
}

[Serializable]
public sealed class RoadNode
{
    public float x;
    public float y;
    public string cityId;
    public bool isBalticExit;

    public MapCity City { get; private set; }
    public string CityName => City?.name ?? string.Empty;
    public Vector2 Position => City?.Position ?? MapCoordinates.ToWorld(new Vector2(x, y));

    internal void BindCity(MapCity city) => City = city;
}

[Serializable]
public sealed class RoadEdge
{
    public int a;
    public int b;
    public RoadPoint[] points;
}

[Serializable]
public sealed class RoadPoint
{
    public float x;
    public float y;
    public Vector2 Position => MapCoordinates.ToWorld(new Vector2(x, y));
}
