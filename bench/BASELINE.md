# Benchmark baseline

2026-12-13, commit e6e76cd+, arm64 macbookair.home. `tools/bench.sh` compares against this; `tools/bench.sh --set` replaces it. Camera at game speeds (zoom 15 m–6 km, train 40 m/s, plane 80 m/s, map drag 300 m/s, orbit, high pass 300 m/s at 3 km), vsync off, 1280×800, mobile renderer. Compare runs of one session only (the M1 Air throttles: the same commit gave 150 and 75 fps on different runs).

## 128 km world

| phase | avg fps | 1 % low | worst ms | frames > 33 ms | biggest costs (ms a frame) |
|---|---|---|---|---|---|
| zoom | 48.9 | 20.0 | 58.6 | 49 | Main 19.06, Jobs 11.79, Props 4.0, Coast 3.87, Sea 0.48, Wild 0.15 |
| train | 71.2 | 29.9 | 41.1 | 7 | Main 4.21, Coast 3.01, Props 2.01, Sea 0.37, Clouds 0.03, Wild 0.01 |
| plane | 44.9 | 23.2 | 51.0 | 22 | Main 5.34, Coast 3.1, Props 3.07, Sea 0.16, Wild 0.03, Jobs 0.03 |
| drag | 53.5 | 19.2 | 57.3 | 51 | Main 6.66, Coast 3.83, Props 3.74, Sea 0.25, World 0.12, Ground 0.07 |
| orbit | 43.0 | 20.6 | 49.3 | 38 | Main 7.01, Coast 4.46, Props 3.7, Sea 0.34, Wild 0.1, World 0.09 |
| high | 39.4 | 10.6 | 110.6 | 60 | Main 8.46, Props 4.86, Coast 4.35, Sea 0.65, People 0.26, Villages 0.14 |

## 8 km world

| phase | avg fps | 1 % low | worst ms | frames > 33 ms | biggest costs (ms a frame) |
|---|---|---|---|---|---|
| zoom | 79.3 | 38.7 | 43.1 | 1 | Main 3.68, Props 2.35, Jobs 1.07, Wild 0.23, Clouds 0.12, Grass 0.08 |
| train | 82.1 | 34.9 | 35.1 | 2 | Main 2.1, Props 1.98, Wild 0.3, Grass 0.07, Clouds 0.05, People 0.0 |
| plane | 85.0 | 52.9 | 21.3 | 0 | Main 1.76, Props 1.66, Clouds 0.18, Wild 0.07, Audio 0.0, Sea 0.0 |
| drag | 90.9 | 45.4 | 26.3 | 0 | Main 2.57, Props 2.42, Wild 0.31, Clouds 0.14, Grass 0.05, Villages 0.01 |
| orbit | 66.4 | 40.4 | 26.9 | 0 | Main 2.62, Props 2.47, Wild 0.36, Clouds 0.06, Grass 0.04, People 0.02 |
| high | 82.4 | 35.6 | 36.7 | 1 | Main 1.86, Props 1.74, Clouds 0.28, People 0.0, Wild 0.0, World 0.0 |

128 km, end of run: triangles 5897k: TerrainView 30k, Clouds 768k, CoastView 492k, Props 3562k, Sky3D 164k; nodes by view: VillageView 2194, WaterView 356, TerrainView 263, FarmView 145, props 2475

8 km, end of run: triangles 1703k: TerrainView 41k, Clouds 934k, VillageView 65k, CoastView 59k, Props 557k; nodes by view: VillageView 652, TerrainView 125, CoastView 81, props 1685
