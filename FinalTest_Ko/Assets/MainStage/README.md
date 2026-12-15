# MainStage — The Foundry

## 실행
`Assets/Scenes/MainStage.unity`를 열고 Play를 누릅니다. Game 뷰를 클릭하면 마우스가 잠깁니다.

- WASD: 이동 / 마우스: 시점
- 왼쪽 Shift: 달리기 / Space: 점프
- F: 손전등 / Esc: 커서 해제

Player의 MainStagePlayer 컴포넌트에서 속도, 점프 높이, 중력, 감도와 상하 시야 제한을 조절할 수 있습니다. CharacterController는 높이 1.8m, 반경 0.32m, 계단 허용 높이 0.3m로 구성했습니다.

## 공간 구성
SVG 평면도 기준 북쪽은 Unity +Z입니다. 중앙 조립동에서 서쪽 창고, 동쪽 폐상점, 북쪽 폐허 골목, 남쪽 지하 통로로 연결됩니다. 창고와 상점의 북쪽 출구는 골목을 통해 연결되어 두 방향으로 순환할 수 있습니다. 남쪽 통로는 약 2.6m 내려가는 막다른 서비스 구역입니다. 조립동 북서쪽에는 계단으로 올라가는 정비 데크가 있습니다.

5개 ZombieEntry 마커는 주황색 Gizmo, PlayerSpawn 및 향후 장비 공간은 청록색 Gizmo로 표시됩니다. 현재 좀비, 무기, 웨이브, NavMesh 베이크는 포함하지 않습니다. 주요 구조와 장애물에는 Collider가 있고 작은 풀·파편·종이는 이동을 방해하지 않습니다.

## 파일
- `Assets/Scenes/MainStage.unity`: 저장된 실제 오브젝트와 컴포넌트를 포함하는 씬
- `Assets/MainStage/Scripts/MainStagePlayer.cs`: 새 Input System 기반 FPS 조작과 안내 HUD
- `Assets/MainStage/Scripts/MainStageMarker.cs`: 확장 지점 및 에디터 Gizmo
- `Assets/MainStage/Materials`: URP 재질, 절차적 표면 텍스처, 후처리
- `Assets/MainStage/Meshes`: 파손된 유리와 벽돌 조각
- `Assets/MainStage/Editor/MainStageBuilder.cs`: 씬 생성 및 경로 검사
- `Assets/MainStage/Editor/MainStageVerification.cs`: 제작용 Play Mode 검사 도구

씬 생성기는 이미 존재하는 Stage01을 덮어쓰지 않습니다. 일반 임포트나 Play 시 맵을 다시 생성하지 않습니다. 기존 SampleScene, 입력 액션, 렌더 파이프라인 설정을 유지합니다. Build Settings에는 Stage01을 추가합니다.

## 검증
`Tools > Stage01 > Validate saved scene`은 열린 Stage01의 플레이어 연결, 진입점 수, 주 경로의 바닥과 통과 공간을 검사합니다. 제작 시 자동 검사 결과는 프로젝트 루트 `Artifacts/Stage01-validation.txt`, 카메라 렌더는 `Artifacts/Stage01-*.png`에 기록됩니다.

Play Mode 검사는 CharacterController의 동일한 이동 함수를 직접 실행하는 방식입니다. OS 키보드·마우스 이벤트를 실제로 누르는 자동 검사는 아닙니다. Game 뷰에서 입력, 감도, Esc/클릭 잠금 동작을 최종 확인할 수 있습니다.

직접 만든 로우 폴리 구조물과 재질을 사용하며, 제공된 사진은 형태·색감 참고용으로만 사용했습니다.

## 내부 환경 개선 v2

- 백업: `Assets/MainStage/Backups/Stage01_BeforeInteriorDetail.unity`
- 새 자산: `Assets/MainStage/InteriorDetail/Prefabs`, `Meshes`, `Materials`
- 생성 코드: `Assets/MainStage/Editor/MainStageInteriorUpgrade.cs`
- 시각 보정: `Assets/MainStage/Editor/MainStageInteriorPolish.cs`
- 씬 Hierarchy: `Stage01/Interior Detail v2`, 아래에 산업시설·창고·폐상점·서비스 통로별 그룹

19종의 재사용 프리팹으로 발전기, 제어반, 공구 작업대, 컴퓨터 책상, 넘어진 의자·카트·선반, 열린 캐비닛, 적재 팔레트, 사다리, 배전함, 환기구, 고장 난 등, 병·캔·서류·케이블·잔해 등을 구성했습니다. 작은 모델 부품은 프리팹별·재질별 메시로 합쳤으며, 작은 장식에는 Collider를 넣지 않았습니다. 추가 실시간 조명은 그림자 없는 비상등 2개입니다.

주요 벽과 건물 배치, Player 스크립트와 컴포넌트, Main Camera, 스폰 및 좀비 진입점은 유지했습니다. 벽의 반복 균열 패턴은 별도 노후 석고 재질로 완화하고, 특정 모서리에만 가지 모양 균열·물때·식생·깨진 타일을 집중시켰습니다. 백업 씬의 기존 재질 자산은 유지했습니다.

검증 기록은 `Artifacts/Stage01-interior-report.txt` 및 `Artifacts/Stage01-validation.txt`에 있습니다. 추가 근접 렌더는 `Stage01-workbench.png`, `Stage01-generator.png`, `Stage01-storage.png`, `Stage01-office.png`입니다. 실제 하드웨어 FPS 프로파일링이나 좀비 NavMesh 검증은 수행하지 않았습니다.

## 난간 및 건물 외피 보강 v3

- 백업: `Assets/MainStage/Backups/Stage01_BeforeShellRepair.unity`
- 구현: `Assets/MainStage/Editor/MainStageShellRepair.cs`
- Hierarchy: `Stage01/Structural completion v3`
- 정비 데크의 앞·뒤·양옆 난간, 계단 양쪽 손잡이, 중간 가로대, 지지 기둥과 고정판을 완성했습니다. 계단 진입부는 열어 두었습니다.
- 창고와 폐상점의 누락된 측벽·모서리·출입구 상부를 채우고 중앙 건물과의 연결 통로에 벽과 천장을 추가했습니다.
- 지붕은 연속된 판넬과 지지보로 재구성하고 프레임 있는 제한된 천창·파손부를 남겼습니다. 중앙 건물의 박공벽도 막았습니다.
- 건물 사이에는 지붕 있는 하역장 2곳, 기둥·가새·파손 담장·적재물·잔해를 배치했습니다. 기존 순환 경로와 좀비 진입점은 유지했습니다.
- 검증: `Artifacts/Stage01-shell-repair.txt`. 245개 경로, 난간 6개 지점, 데크 입구 통과 검사 및 Play Mode 이동·달리기·점프·충돌·계단·지하 경사로 검사를 통과했습니다.
- 화면: `Artifacts/Stage01-railings.png`, `Artifacts/Stage01-loading-court.png`, `Artifacts/Stage01-hall.png`, `Artifacts/Stage01-shop.png`.
