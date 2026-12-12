# Global map

The MapScene JourneyController traverses RoadGraph.json, not JourneyRouteDefinition steps. The existing route asset is read only as a pool of event content. The old point/path registries and their scene objects have been removed.

Map coordinates are normalized, bottom-left origin, mapped to 8.192 x 6.5 world units. The baked road ribbons follow extracted pixel centerlines. Green marker names are transcribed from cities.png. To rebake: install pillow, numpy, scipy, scikit-image, then run `python Tools/GlobalMap/extract_roads.py`. Review the annotated source if adding/reordering green markers: names are ordered top-to-bottom. One tiny annotation gap is healed with a bounded 0.015 normalized-distance threshold.

Choose a direction near the token. Travel continues through degree-two intermediate nodes, stops at junctions, dead ends and cities. Encounter content is chosen randomly from eligible existing event assets at distance intervals; closing an encounter resumes the same edge. Inventory, encyclopedia and menu pause travel. Discovery and trail survive scene transitions in GameState, and reset on New Game; they are not a disk save system.

Enter-city integration is available for existing Oreshek, Ladoga, Novgorod and Torzhok city content. Other cities are reachable named map destinations; additional city interiors require CityDefinition assets.

Validation: open MapScene and Play; `Hanseatic/Global Map/Run Smoke Tests` checks direction, movement, pause, discovery, trail and encounter interruption. `Check Runtime` logs current state. Stop Play after tests. Backups: Temp/restore/GlobalMap-20261212.
