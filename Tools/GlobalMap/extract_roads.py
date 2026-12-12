import argparse
from collections import Counter
import json
import math
from pathlib import Path
import re
from tempfile import NamedTemporaryFile

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree
from skimage.morphology import skeletonize


TOOL_DIR = Path(__file__).resolve().parent
PROJECT = TOOL_DIR.parents[1]
MAP_DIR = PROJECT / "Assets/Art/UI/Resources/Hanseatic/Map"
WIDTH, HEIGHT = 2048, 1625
BALTIC_MOUTH = (737 / WIDTH, 1 - 511 / HEIGHT)
GAP_LIMIT = 0.015


def xy(point):
    return point["x"], point["y"]


def load_catalog():
    catalog = json.loads((MAP_DIR / "Cities.json").read_text(encoding="utf-8-sig"))
    cities = catalog["cities"]
    ids = set()
    for city in cities:
        city_id = city["id"]
        if not re.fullmatch(r"[a-z0-9]+(?:-[a-z0-9]+)*", city_id) or city_id in ids:
            raise ValueError(f"Invalid or duplicate city ID: {city_id}")
        if not city["name"].strip():
            raise ValueError(f"City {city_id} has no name")
        validate_point(city)
        ids.add(city_id)
    if catalog["startCityId"] not in ids:
        raise ValueError("The starting city is missing from Cities.json")
    validate_city_definitions(cities)
    return catalog


def validate_city_definitions(cities):
    enum_source = (PROJECT / "Assets/Scripts/MapScripts/LocationId.cs").read_text(encoding="utf-8-sig")
    enum_names = [name.strip() for name in enum_source.split("{")[1].split("}")[0].split(",") if name.strip()]
    city_locations = [city["locationId"] for city in cities if "locationId" in city]
    if len(set(city_locations)) != len(city_locations) or any(location not in enum_names for location in city_locations):
        raise ValueError("Cities.json contains an unknown or duplicate LocationId")

    source = (PROJECT / "Assets/Scenes/CityScene.unity").read_text(encoding="utf-8-sig")
    definitions = re.search(r"^  cityDefinitions:\n((?:  - \{[^\n]+\}\n)+)", source, re.MULTILINE)
    if definitions is None:
        raise ValueError("CityScene has no cityDefinitions list")
    bound = set(re.findall(r"guid: ([0-9a-f]{32})", definitions[1]))
    for asset in (PROJECT / "Assets/Data/Cities").glob("*.asset"):
        meta = asset.with_suffix(".asset.meta").read_text(encoding="utf-8-sig")
        guid = re.search(r"^guid: ([0-9a-f]{32})$", meta, re.MULTILINE)[1]
        if guid not in bound:
            continue
        bound.remove(guid)
        value = int(re.search(r"^  location: (\d+)$", asset.read_text(encoding="utf-8-sig"), re.MULTILINE)[1])
        if value >= len(enum_names) or enum_names[value] not in city_locations:
            raise ValueError(f"Configured city has no matching LocationId in Cities.json: {asset.name}")
    if bound:
        raise ValueError(f"Missing city definition assets: {', '.join(sorted(bound))}")


def extract_topology(cities):
    with Image.open(TOOL_DIR / "cities.png") as source:
        r, g, b, alpha = np.asarray(source.convert("RGBA").resize((WIDTH, HEIGHT))).transpose(2, 0, 1)
    green = (g > 140) & (r < 110) & (b < 110) & (alpha > 128)
    roads = (((r > 140) & (g < 110) & (b < 110)) | green) & (alpha > 128)
    pixels = set(map(tuple, np.argwhere(skeletonize(ndimage.binary_closing(roads, iterations=2)))))
    adjacency = {}
    for y, x in pixels:
        adjacency[y, x] = [
            (y + dy, x + dx)
            for dy in (-1, 0, 1) for dx in (-1, 0, 1)
            if (dy or dx) and (y + dy, x + dx) in pixels
        ]

    pixel_list = list(pixels)
    tree = cKDTree(pixel_list)
    city_pixels = []
    for city in cities:
        distance, pixel_index = tree.query(((1 - city["y"]) * HEIGHT, city["x"] * WIDTH))
        if distance > 12:
            raise ValueError(f"City {city['id']} is too far from the source road network")
        city_pixels.append(pixel_list[pixel_index])

    critical = {point for point, neighbors in adjacency.items() if len(neighbors) != 2}
    critical.update(city_pixels)
    nodes, lookup = cluster_nodes(critical, adjacency)
    for city, pixel in zip(cities, city_pixels):
        node = nodes[lookup[pixel]]
        if "cityId" in node:
            raise ValueError(f"Cities {node['cityId']} and {city['id']} share a road node")
        node.update(x=city["x"], y=city["y"], cityId=city["id"])

    edges = trace_edges(nodes, lookup, adjacency)
    bridge_small_gaps(nodes, edges)
    mark_baltic_exit(nodes, edges)
    return remove_isolated_nodes(nodes, edges)


def cluster_nodes(critical, adjacency):
    nodes, lookup = [], {}
    for point in sorted(critical):
        if point in lookup:
            continue
        index = len(nodes)
        stack, group = [point], []
        lookup[point] = index
        while stack:
            current = stack.pop()
            group.append(current)
            for neighbor in adjacency[current]:
                if neighbor in critical and neighbor not in lookup:
                    lookup[neighbor] = index
                    stack.append(neighbor)
        nodes.append({
            "x": float(np.mean([x for _, x in group])) / WIDTH,
            "y": 1 - float(np.mean([y for y, _ in group])) / HEIGHT,
        })
    return nodes, lookup


def trace_edges(nodes, lookup, adjacency):
    edges, visited = [], set()
    for point, start in lookup.items():
        for neighbor in adjacency[point]:
            key = tuple(sorted((point, neighbor)))
            if key in visited or lookup.get(neighbor) == start:
                continue
            path = [point, neighbor]
            visited.add(key)
            previous, current = point, neighbor
            while current not in lookup:
                following, = (pixel for pixel in adjacency[current] if pixel != previous)
                visited.add(tuple(sorted((current, following))))
                path.append(following)
                previous, current = current, following

            end = lookup[current]
            if end == start or len(path) < 4:
                continue
            points = [point_coords(nodes[start])]
            points.extend({"x": x / WIDTH, "y": 1 - y / HEIGHT} for y, x in path[2:-2:3])
            points.append(point_coords(nodes[end]))
            edges.append({"a": start, "b": end, "points": points})
    return edges


def point_coords(node):
    return {"x": node["x"], "y": node["y"]}


def connections(nodes, edges):
    adjacency = [[] for _ in nodes]
    for edge in edges:
        a, b = edge["a"], edge["b"]
        adjacency[a].append(b)
        adjacency[b].append(a)
    return adjacency


def connected_from(start, adjacency):
    seen, order = {start}, [start]
    for current in order:
        for neighbor in adjacency[current]:
            if neighbor not in seen:
                seen.add(neighbor)
                order.append(neighbor)
    return seen, order


def bridge_small_gaps(nodes, edges):
    while True:
        adjacency = connections(nodes, edges)
        seen, components = set(), []
        for i, neighbors in enumerate(adjacency):
            if i in seen or not neighbors:
                continue
            component, order = connected_from(i, adjacency)
            seen.update(component)
            components.append(order)

        if len(components) < 2:
            return

        best = min(
            (math.dist(xy(nodes[i]), xy(nodes[j])), i, j)
            for n, component in enumerate(components)
            for other in components[n + 1:]
            for i in component for j in other
        )
        distance, a, b = best
        if distance > GAP_LIMIT:
            return
        edges.append({"a": a, "b": b, "points": [point_coords(nodes[a]), point_coords(nodes[b])]})


def mark_baltic_exit(nodes, edges):
    index = min(range(len(nodes)), key=lambda i: math.dist(xy(nodes[i]), BALTIC_MOUTH))
    node = nodes[index]
    if math.dist(xy(node), BALTIC_MOUTH) > GAP_LIMIT or "cityId" in node:
        raise ValueError("Could not locate the Baltic exit near the Neva mouth")
    if len(connections(nodes, edges)[index]) != 1:
        raise ValueError("The Baltic exit must be a terminal node")
    node["isBalticExit"] = True


def remove_isolated_nodes(nodes, edges):
    linked = {edge[end] for edge in edges for end in ("a", "b")}
    kept, remap = [], {}
    for i, node in enumerate(nodes):
        if i not in linked and "cityId" not in node and "isBalticExit" not in node:
            continue
        remap[i] = len(kept)
        kept.append(node)
    for edge in edges:
        edge["a"], edge["b"] = remap[edge["a"]], remap[edge["b"]]
    return {"nodes": kept, "edges": edges}


def validate_point(point):
    if any(not math.isfinite(value) or not 0 <= value <= 1 for value in xy(point)):
        raise ValueError(f"Invalid normalized point: {point}")


def validate_graph(graph, catalog):
    nodes, edges = graph["nodes"], graph["edges"]
    cities = {city["id"]: city for city in catalog["cities"]}
    seen_cities = Counter(node["cityId"] for node in nodes if "cityId" in node)
    if seen_cities != Counter({city_id: 1 for city_id in cities}):
        raise ValueError("Every catalog city must appear exactly once in the graph")

    for node in nodes:
        validate_point(node)
        if "cityId" in node and xy(node) != xy(cities[node["cityId"]]):
            raise ValueError(f"City coordinates changed: {node['cityId']}")

    pairs = set()
    for edge in edges:
        a, b = edge["a"], edge["b"]
        pair = tuple(sorted((a, b)))
        if not (0 <= a < len(nodes) and 0 <= b < len(nodes)) or a == b or pair in pairs:
            raise ValueError(f"Invalid or duplicate edge: {a}–{b}")
        pairs.add(pair)
        points = edge["points"]
        if len(points) < 2 or xy(points[0]) != xy(nodes[a]) or xy(points[-1]) != xy(nodes[b]):
            raise ValueError(f"Edge endpoints do not match nodes: {a}–{b}")
        for point in points:
            validate_point(point)
        if any(xy(first) == xy(second) for first, second in zip(points, points[1:])):
            raise ValueError(f"Zero-length segment: {a}–{b}")

    start = next(i for i, node in enumerate(nodes) if node.get("cityId") == catalog["startCityId"])
    adjacency = connections(nodes, edges)
    exits = [i for i, node in enumerate(nodes) if node.get("isBalticExit")]
    if len(exits) != 1 or len(adjacency[exits[0]]) != 1 or "cityId" in nodes[exits[0]]:
        raise ValueError("Expected one terminal Baltic exit")

    reached, _ = connected_from(start, adjacency)
    if len(reached) != len(nodes):
        raise ValueError(f"Unreachable road nodes: {len(nodes) - len(reached)}")


def main():
    parser = argparse.ArgumentParser(description="Generate the road graph from the checked-in city catalog and raster.")
    parser.add_argument("--check", action="store_true", help="Validate and compare with RoadGraph.json without writing.")
    args = parser.parse_args()
    output = MAP_DIR / "RoadGraph.json"
    catalog = load_catalog()
    graph = extract_topology(catalog["cities"])
    validate_graph(graph, catalog)
    if args.check:
        persisted = json.loads(output.read_text(encoding="utf-8-sig"))
        validate_graph(persisted, catalog)
        if graph != persisted:
            raise SystemExit("RoadGraph.json differs from the generated graph")
    else:
        with NamedTemporaryFile(mode="w", encoding="utf-8", dir=output.parent, suffix=".tmp", delete=False) as file:
            staging = Path(file.name)
            json.dump(graph, file, ensure_ascii=False, separators=(",", ":"))
        try:
            staging.replace(output)
        finally:
            staging.unlink(missing_ok=True)
    print(f"{len(graph['nodes'])} nodes, {len(graph['edges'])} edges, {len(catalog['cities'])} cities")


if __name__ == "__main__":
    main()
