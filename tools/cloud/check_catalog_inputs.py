#!/usr/bin/env python3
"""Second opinion on fixture assets; this does not run the game's C# validator."""
from pathlib import Path
import heapq
import json

DATA = Path(__file__).resolve().parents[2] / 'data'


def check(world):
    if world['schemaVersion'] != 1:
        return 'schema'
    ids = [row['id'] for group in ('ports', 'goods', 'hulls', 'companies') for row in world[group]]
    if len(set(ids)) != len(ids):
        return 'duplicate-id'
    ports = {p['id']: p for p in world['ports']}
    goods = {g['id']: g for g in world['goods']}
    if any(not (-90 <= p['lat'] <= 90 and -180 <= p['lon'] <= 180) for p in ports.values()):
        return 'coordinate'
    if any(g['baseCents'] < 10 or g['targetStock'] < 2 for g in goods.values()):
        return 'good-range'
    if any(p['market'].keys() != goods.keys() for p in ports.values()):
        return 'market-coverage'
    if any(not 650 <= n <= 2000 for p in ports.values() for n in p['market'].values()):
        return 'multiplier'
    if any(c['home'] not in ports for c in world['companies']):
        return 'home-reference'
    lanes = world['lanes']
    if any(e['from'] not in ports or e['to'] not in ports or e['from'] == e['to'] for e in lanes):
        return 'lane-reference'
    if any(len(t) != 12 or not all(0 < d <= 365 for d in t)
           for e in lanes for t in (e['forwardDays'], e['returnDays'])):
        return 'timetable'
    durations = []
    for m in range(12):
        graph = {p: {} for p in ports}
        for edge in lanes:
            a, b = edge['from'], edge['to']
            graph[a][b] = edge['forwardDays'][m]
            graph[b][a] = edge['returnDays'][m]
        for origin in ports:
            queue, distance = [(0, origin)], {origin: 0}
            while queue:
                so_far, cur = heapq.heappop(queue)
                if so_far != distance[cur]:
                    continue
                for dest, days in graph[cur].items():
                    candidate = so_far + days
                    if candidate < distance.get(dest, float('inf')):
                        heapq.heappush(queue, (candidate, dest))
                        distance[dest] = candidate
            if distance.keys() != ports.keys():
                return 'disconnected'
            durations.extend(d for key, d in distance.items() if key != origin)
    return durations


if __name__ == '__main__':
    valid = check(json.loads((DATA / 'world.json').read_text(encoding='utf-8')))
    if not isinstance(valid, list):
        raise SystemExit(f'world.json: {valid}')
    fixtures = sorted((DATA / 'invalid').glob('*.json'))
    if len(fixtures) != 10:
        raise SystemExit(f'Expected 10 fixtures, found {len(fixtures)}')
    for path in fixtures:
        expected = path.stem.split('-', 1)[1]
        actual = check(json.loads(path.read_text(encoding='utf-8')))
        if expected != actual:
            raise SystemExit(f'{path.name}: expected {expected}, got {actual}')
    print(f'catalog input audit: fixtures={len(fixtures)}/10; routes={len(valid)}; days={min(valid)}..{max(valid)}')
