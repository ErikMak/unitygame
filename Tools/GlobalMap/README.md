# Global map

The MapScene JourneyController traverses RoadGraph.json and reads its encounter pool from the MapScene Inspector.

Map coordinates are normalized, with the origin at the bottom left, and mapped to an 8.192 x 6.5 world. The authoritative city catalog is `Assets/Art/UI/Resources/Hanseatic/Map/Cities.json`. It holds stable IDs, names, city coordinates and gameplay location IDs. The generated road graph links to the catalog by ID. The annotated raster `Tools/GlobalMap/cities.png` is an offline input and is outside the Player's Resources.

Set up Python 3.13 and install the pinned dependencies:

    python -m pip install -r Tools/GlobalMap/requirements.txt

To verify the checked-in graph without writing, run `python Tools/GlobalMap/extract_roads.py --check`. To regenerate it, run the same command without `--check`. The generator validates the catalog and its bindings in CityScene, edge geometry, full reachability from the start, and the terminal Baltic node before replacing the output. It snaps catalog coordinates to the annotated road network and heals small annotation gaps up to 0.015 normalized units.

Choose a direction near the token. Travel continues through degree-two intermediate nodes and stops at junctions, dead ends and cities. Reaching the sea end of the Neva west of Oreshek loads EndScene. MVPGameRules sets the deadline (20 days) and gold target. Every named city can be visited, using the Novgorod model until it has its own. Encounter content is chosen randomly from eligible existing event assets at distance intervals; closing an encounter resumes the same edge. Inventory, encyclopedia and menu pause travel. Discovery and trail survive scene transitions in GameState and reset on New Game. The trail preserves sampled points and shares baked mesh chunks across city visits. An exact endpoint is added at each node.

Validation: open MapScene and Play; `Hanseatic/Global Map/Run Smoke Tests` checks direction, movement, pause, discovery, trail and encounter interruption. `Check Runtime` logs current state. Stop Play after tests. Backups: Temp/restore/GlobalMap-20261212.
