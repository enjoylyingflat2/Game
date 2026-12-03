#!/usr/bin/env python3
"""Optional offline cross-check (GDAL/OGR). No map geometry is bundled with the game."""
import argparse
import json
from pathlib import Path

from osgeo import ogr

parser = argparse.ArgumentParser()
parser.add_argument('--land', default='/usr/share/qgis/resources/data/world_map.gpkg')
parser.add_argument('--layer', default='countries')
parser.add_argument('--world', type=Path, default=Path(__file__).resolve().parents[2] / 'data' / 'world.json')
args = parser.parse_args()
world = json.loads(args.world.read_text(encoding='utf-8'))
ports = {p['id']: p for p in world['ports']}
ogr.UseExceptions()
dataset = ogr.Open(args.land)
layer = dataset.GetLayerByName(args.layer)
if layer is None or layer.GetSpatialRef() is None or not layer.GetSpatialRef().IsGeographic():
    raise SystemExit('Expected a geographic-degree land polygon layer')
count = segments = 0
for lane in world['lanes']:
    pts = [ports[lane['from']], *lane['via'], ports[lane['to']]]
    for i, (a, b) in enumerate(zip(pts, pts[1:])):
        line = ogr.Geometry(ogr.wkbLineString)
        for pt in (a, b):
            line.AddPoint_2D(pt['lon'], pt['lat'])
        xmin, xmax, ymin, ymax = line.GetEnvelope()
        layer.SetSpatialFilterRect(xmin, ymin, xmax, ymax)
        segments += 1
        for feat in layer:
            if line.Intersects(feat.GetGeometryRef()):
                print(f"LAND: {lane['from']} → {lane['to']}, segment {i}, feature {feat.GetFID()}")
                count += 1
print(f"lanes={len(world['lanes'])} segments={segments} land_intersections={count}")
raise SystemExit(bool(count))
