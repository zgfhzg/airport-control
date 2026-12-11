# AIRPORT FLOW · Unity iOS

**Keep the airport moving.** iPhone을 첫 대상으로 하는 가로형 오프라인 공항 관제 게임입니다. Unity 6.3 LTS, Universal 2D, C#, Input System, uGUI로 구성했습니다. Unity 프로젝트는 이 문서와 Assets, Packages, ProjectSettings가 있는 **AirportFlowUnity** 폴더입니다.

## Mac에서 열고 플레이하기

1. Unity Hub에서 **6000.3.30f1 (Unity 6.3 LTS)**과 같은 버전의 **iOS Build Support**를 설치합니다. 이 조합으로 Xcode 27.2에서 빌드하고 iOS 27.2.1 실기기에서 게임 시작 화면을 확인했습니다.
2. Unity Hub에서 **Add project from disk**로 AirportFlowUnity를 엽니다. 최초 패키지 가져오기에는 인터넷 연결이 필요합니다. 설치된 앱의 플레이는 오프라인입니다.
3. 가져오기 후 자동으로 설정된 **Operations** 씬을 엽니다. 씬이 열리지 않았으면 **Tools → Airport Flow → Setup Game**을 실행합니다. Unity가 Input System 적용을 위해 재시작을 요청하면 재시작합니다.
4. Game View를 가로 비율로 선택하고 **Play**를 누릅니다. 메인 메뉴에서 **New Game**을 선택합니다. 새 게임은 공항을 고른 뒤 첫 항공편을 게이트에 배정하면 시계가 시작됩니다.

Setup Game은 Universal 2D Renderer와 URP Asset, 직교 카메라, uGUI Canvas, Input System EventSystem, 공항 미리보기, 소형기·중형기·활주로·게이트·유도로 Prefab을 구성합니다. 생성된 씬을 빌드 목록 첫 순서에 등록합니다. 다시 실행하면 구성된 씬과 Prefab을 사용합니다.

## GitHub 변경 사항 받기

GitHub의 `main`에 올라온 변경 사항은 이 프로젝트 폴더에서 `git pull --ff-only`로 받습니다. iPhone에서 업데이트를 확인하려면 아래 iOS 절차대로 새 Xcode 프로젝트를 내보낸 뒤, 연결한 iPhone을 선택하고 **Product → Run**을 실행합니다.

### Mac에서 빌드하고 GitHub Releases로 배포하기

`Checks/publish_ios_release.sh`는 GitHub `main`의 커밋을 별도 폴더에 받아 Unity와 Xcode에서 빌드합니다. `Assets`, `Packages`, `ProjectSettings`가 마지막 배포 이후 바뀌었으면 커밋별 `ios-<커밋>` 릴리스에 서명 전 `.ipa`와 SHA-256 확인 파일을 올립니다. 빌드용 Mac에서는 Unity iOS Build Support, Xcode, GitHub CLI 로그인이 필요합니다. 자동 실행에 사용하는 macOS LaunchAgent의 이름은 `com.airportflow.release`이고, 빌드 로그는 `~/Library/Caches/AirportFlowRelease/build.log`에 남습니다.

설치할 iPhone의 잠금을 풀고 USB 또는 같은 Wi-Fi 네트워크로 Mac에 연결한 뒤 아래 명령을 실행합니다. Wi-Fi로 처음 연결할 때는 Xcode의 **Device Hub → + → Pair Nearby Device…**에서 iPhone을 페어링합니다. 스크립트는 최신 릴리스를 내려받아 Mac에 있는 개발 프로필로 서명하고 같은 iPhone에 설치합니다. 개발 프로필이 만료되면 Xcode에서 해당 iPhone을 선택해 한 번 실행한 뒤 다시 시도합니다. 특정 릴리스를 설치할 때는 스크립트 뒤에 `ios-<커밋>` 태그를 붙입니다.

```bash
bash Checks/install_ios_release.sh
```

설치 스크립트는 설치한 릴리스 태그를 출력하고 iPhone에서 앱을 새로 실행합니다. 실행 중인 앱을 다시 열어 보는 경우와 구분하려면, iPhone 앱 전환기에서 Airport Flow 카드를 위로 밀어 종료한 뒤 홈 화면에서 다시 여세요. 메인 메뉴의 **New Game**에서 공항을 고르고 1단계부터 시작합니다.

## iPhone에서 케이블 없이 업데이트 받기

업데이트 지원이 들어간 빌드를 처음 한 번 설치합니다. Apple 팀이 아직 없다면 위 개발용 설치 경로를 사용하고, 팀이 준비돼 있다면 아래 TestFlight 경로로 시작할 수 있습니다.

### 게임 데이터

- iPhone에서 앱을 시작하면 공개 GitHub 저장소의 [콘텐츠 채널](Content/airport-content-v1.json)을 한 번 조회합니다. **Menu → Control Policies → Device & Updates → Check Content Updates**에서 다시 확인할 수 있습니다. 첫 화면과 게임 진행에 네트워크 연결은 필요 없습니다.
- 현재 데이터 채널은 단계별 도착 간격, 중형기 비중, 돌발 상황 간격을 제공합니다. 배포할 때 `revision`을 올리고 `schema`는 기존 형식이 호환되는 동안 1로 유지합니다. JSON의 변경은 기본 개발용 빌드 감시 대상 밖이므로, 데이터만 바꾸면 기존 GitHub 릴리스 빌드는 건너뜁니다. 맵 파일·이미지 다운로드 형식은 이번 채널에 포함하지 않았습니다.
- 앱은 형식, 파일 크기, 값 범위, 버전을 검사합니다. 확인된 JSON은 별도 로컬 저장 슬롯에 기록하고 다음 앱 실행 때 불러옵니다. 내려받은 설정은 다음 실행에서 시작하는 새 판의 예약부터 적용됩니다. 오프라인이거나 파일이 손상되면 이전에 검증한 데이터 또는 앱에 내장된 기본값을 사용합니다. 이전 수치로 되돌리려면 그 수치를 더 높은 `revision`으로 발행하세요.
- 실기기에서는 새 `revision`을 내려받아 앱을 완전히 닫고 다시 열고, 새 판의 항공편 간격과 오프라인에서 새 판이 시작되는지 확인합니다. 실제 네트워크 요청 내용을 바탕으로 배포 시 개인정보 고지를 재검토합니다.

### 코드 변경과 새 기능

iOS 앱 바이너리는 Apple 서명으로 배포합니다. App Store에 공개하지 않고 테스트하려면 Apple Developer Program 팀에 등록한 뒤 App Store Connect에 `com.airportflow.dev.seokhyun`의 앱 레코드를 만들고 내부 테스트 그룹에 본인을 추가합니다. 개발 설치에 무료 Personal Team을 썼다면 유료 팀에서 해당 식별자를 등록할 수 있는지 먼저 확인하고, 첫 TestFlight 빌드에서 최고 기록과 설정이 유지되는지 확인합니다.

Xcode에서 유료 팀으로 로그인한 상태로 Mac의 저장소에서 아래를 실행합니다. 인수 두 번째는 App Store Connect에 이 버전으로 올린 값보다 큰 빌드 번호입니다. 필요한 Xcode와 SDK는 제출 시점의 Apple 요구사항을 확인합니다. 확인한 SDK 하한은 `AIRPORT_FLOW_IOS_MIN_SDK`에 설정할 수 있습니다.

```bash
bash Checks/archive_ios_testflight.sh YOUR_TEAM_ID 2
```

스크립트는 현재 Git 커밋에서 같은 Unity 버전으로 내보낸 다음, 지정한 팀으로 서명한 아카이브를 `Builds/TestFlight/`에 만들고 앱의 메타데이터를 검사합니다. 출력된 `.xcarchive`를 Xcode Organizer에서 열고 **Validate App → Distribute App → App Store Connect → Upload**를 진행하세요. 내부 테스트 그룹에 빌드를 지정하고 아이폰 TestFlight에서 초대를 수락하면, 이후 **Automatic Updates**를 켜고 아이폰으로 새 빌드를 받을 수 있습니다. Mac의 기존 개발용 GitHub Releases 작업은 이 TestFlight 흐름과 별개로 유지됩니다. [Apple TestFlight 개요](https://developer.apple.com/help/app-store-connect/test-a-beta-version/testflight-overview)


## 메인 메뉴와 난이도

앱을 실행하면 메인 메뉴가 열립니다. 진행 중에 다른 앱을 사용하다 돌아오면 공항이 일시정지된 상태로 표시됩니다. 게임 중 **Main Menu**로 나갔을 때는 앱이 실행 중인 동안 **Resume Current Run**으로 같은 판을 이어갈 수 있습니다.

**New Game → 공항 → 난이도 → 스테이지**에서 원하는 판을 고릅니다. 각 공항은 1단계부터 열려 있고, 표시된 이륙 편수를 채우면 같은 공항의 다음 단계가 열립니다. 클리어 화면에서 다음 단계로 이동하거나 방금 끝낸 단계를 다시 플레이할 수 있습니다. 기록은 공항별로 기기에 저장됩니다. 이전 버전의 난이도 클리어 기록은 해당 구간 전체의 클리어로 이어받습니다.

| 난이도 | 스테이지 | 순서대로 필요한 이륙 편수 |
| --- | --- | --- |
| Easy | 1–4 | 3, 4, 6, 5 |
| Normal | 5–7 | 5, 4, 7 |
| Hard | 8–10 | 8, 9, 10 |

새 스테이지는 해당 단계의 공항 시설로 시작합니다. 4단계부터 터미널이 늘고, 8단계부터 출발용 제2활주로와 우회 유도로가 열려 있습니다. **Endless Operations**를 고르면 기존처럼 작은 공항부터 한 판에서 계속 키울 수 있습니다. 하드 8–10단계에는 게이트 크기 **S**(소형), **M**(중형), **L**(대형) 표시와 헬리패드 **H1**이 있습니다. 고정익기는 같은 크기 이상의 게이트를 사용할 수 있고, 헬기는 H1에만 배정할 수 있습니다. 헬기는 활주로와 유도로를 점유하지 않고 H1에서 착륙, 서비스, 이륙을 진행합니다. 자동 관제도 같은 배정 규칙을 따릅니다. **Settings**에서 오디오, 햅틱, 30·60 FPS, 콘텐츠 업데이트를 조정합니다.

## 나만의 공항

메인 메뉴의 **My Airports**와 **New Game → 공항 선택 → My Airports**에서 같은 세 개의 로컬 슬롯을 엽니다. 빈 슬롯을 고르면 이름을 지정하고 넓은 평지 또는 좁은 섬 부지를 선택할 수 있습니다. 각 부지는 활주로 한 개, 게이트 두 개와 기본 유도로를 무료로 제공합니다.

- **건설 크레딧**은 공항별 번호 스테이지를 처음 클리어할 때 획득합니다. Easy는 12, Normal은 18, Hard는 25를 지급합니다. 기존에 완료한 스테이지 보상도 최초 업데이트 시 반영합니다. 세 공항 슬롯이 같은 잔액을 사용합니다.
- **설계** 중에는 게임 시간이 흐르지 않습니다. 유도로, 게이트, **Add Gate → Facilities**의 터미널을 설치할 때 표시된 크레딧을 사용합니다. 유도로 방향 변경과 철거는 무료입니다. 철거한 시설의 비용은 환불되지 않습니다. 구매한 배치와 차감된 잔액은 함께 자동 저장됩니다.
- **Test Flights**에서 소형기, 혼합 편대, 도착 집중 중 하나를 고릅니다. 모든 게이트에 도착·출발 경로가 있고 중형 게이트가 한 곳 이상 필요합니다. 자동 관제가 고정 시간표를 5분 동안 운영합니다. 시험 운항은 설계 슬롯의 배치나 건설 자원을 바꾸지 않습니다.
- 완료 후 출발, 회항, 유도로 대기 시간을 확인할 수 있습니다. **Edit Layout**으로 수정한 뒤 같은 시간표를 돌리면 직전 완료 기록과 비교합니다. 운영 평가가 0이 되어 5분 전에 끝난 시험은 결과를 표시하고 직전 완료 기록을 유지합니다.

## 공항별 대표 스테이지

메인 메뉴의 **Missions** 또는 공항 난이도 화면의 **Airport Challenge**에서 바로 시작할 수 있습니다. 각 대표 스테이지에는 고정 시간표, 제한 시간, 공항별 목표가 있습니다. 모든 항공편을 처리하고 목표를 만족하면 기기에 공항별 클리어 기록이 남습니다. 일반 스테이지 해금은 별도로 진행합니다.

| 공항 | 목표 |
| --- | --- |
| 인천 ICN | 5편을 완료하고, 중형기 3편은 공역 진입 후 20초 안에 착륙을 시작합니다. |
| 오사카 간사이 KIX | 건설 자원 7개로 폐쇄 유도로를 우회해 양쪽을 잇고, 기존 게이트로 4편을 완료합니다. 일시정지 상태로 시작하므로 먼저 건설할 수 있습니다. |
| 후쿠오카 FUK | 게이트 2개로 4분 45초 안에 6편을 완료합니다. 서비스 종료 후 12초 안에 모든 이륙을 허가하면 보너스를 받습니다. |
| 도쿄 하네다 HND | 5편을 완료하고, 그중 2편 이상을 서쪽 터미널 B에서 처리합니다. |
| 암스테르담 스키폴 AMS | 6편을 완료하고, 그중 4편 이상을 폴더반 출발 활주로 36L에서 이륙시킵니다. |
| 런던 히스로 LHR | 5편을 완료하고, 초기 게이트 3곳에서 각각 최소 1편을 처리합니다. |

지도 위 **Next 60s**에서 예정 도착을 보고, 결과 화면에서 목표 달성 여부와 가장 많은 대기가 쌓인 지점을 확인합니다. **Retry Same Schedule**은 같은 시간표와 초기 배치로 시작합니다. 일반 운영 중 메인 메뉴에서 대표 스테이지를 열었다면, 대표 스테이지를 나간 뒤 **Resume Current Run**으로 원래 판을 이어갈 수 있습니다.


## 화면과 아트

공항 지도는 어두운 아스팔트 활주로, 밝은 콘크리트 계류장, 청회색 유리 터미널로 구성합니다. 흰색 활주로 표식과 황색 유도로 선은 서로 다른 시설을 알려줍니다. 항공기마다 날개 폭, 엔진 배치와 꼬리 색을 달리했고, 시설 운영 상태는 지도 표시로 확인할 수 있습니다.

- 메인 메뉴의 **New Game**으로 입장합니다. 지도 위 도착·출발 머리글을 탭해 목록을 펼치거나 접을 수 있습니다. 지도에서 항공기, 게이트 또는 유도로를 탭하면 필요한 세부 조작만 나타납니다.
- 일시정지 화면에서 **Plan While Paused**를 고르면 시계를 멈춘 채 시설을 설계할 수 있습니다. 화면의 재생 아이콘으로 다시 진행합니다.
- 소형기와 중형기의 실루엣, 비행 고도에 따른 그림자, 지상 서비스와 연료 원형 표시, 게이트 푸시백, 새 시설과 완료 알림은 게임 상태를 읽어 표시합니다. 대형기는 국제 단계에서 대형 게이트를 설치한 뒤 운항할 수 있습니다.
- 공통 아트는 `Checks/make_art.py`, 공항별 배경은 `Checks/make_airport_fields.py`로 다시 생성할 수 있습니다. UI에 포함한 Open Sans의 라이선스와 저작권 고지는 `Assets/AirportFlow/Resources/AirportFlow/Typography/`에 있습니다. 기존 씬에서 에디터 미리보기를 새 디자인으로 다시 만들려면 **Tools → Airport Flow → Setup Game**을 실행하세요.

## 조작

| 조작 | 동작 |
| --- | --- |
| 지도나 도착 목록에서 항공편 탭 | 항공편 선택 |
| 대기 중인 도착기 탭 → 강조된 게이트 탭 | 두 번 탭으로 즉시 예약 |
| 도착기에서 게이트까지 끌기 | 같은 게이트 배정을 드래그로 수행 |
| 게이트의 예약 카드 → CANCEL ASSIGNMENT | 착륙 시작 전까지만 배정 취소 |
| 출발 준비 항공기 탭 → 지도 위 CLEAR TAKEOFF | 기체 옆 버튼으로 이륙 허가 |
| TAXIWAY 도구로 격자 사이 드래그 → Confirm | 연결 조건과 예산에 맞는 유도로 설치 |
| ADD GATE 도구로 연결된 끝점 탭 → Confirm | 게이트 설치. 도구막대에서 소형/중형 전환 |
| INSPECT에서 유도로 탭 | 양방향, 일방통행 방향, 철거 설정 |
| REMOVE에서 유도로 탭 → Confirm | 점유·예약 중인 구간은 거부. 앞으로 쓰일 경로라면 측면 우회로가 확보될 때 변경 |
| 핀치, 빈 곳 드래그, 지도 버튼 | 확대, 이동, 최초 지도 위치 복귀 |
| PLAY / PAUSE, 배속 버튼 | 일시정지와 1·2·3배속 전환 |
| MENU → CONTROL POLICIES | 자동 관제 전환, 활주로 우선순위, 게이트 배정 정책 |
| MENU → TRAFFIC MEASUREMENTS | 시설 변경 전후 60초 구간의 처리량과 대기 비교 |
| MENU | 햅틱과 새 세션 |

도착기를 선택하면 규격, 점유, 운항 경로를 충족하는 게이트에 초록색 링을 표시합니다. 성공 메시지와 사용할 수 없는 이유는 게이트 근처에 표시됩니다. 게이트 번호나 항공편 라벨을 눌러도 같은 대상을 선택할 수 있습니다. 도착·출발 목록에서도 해당 항공편을 고르면 지도 중심의 조작이 열립니다. 서비스 중인 항공기를 선택하면 남은 시간이 기체 옆에 표시됩니다.

예약을 취소한 도착기는 남은 연료를 유지하며 대기 상태로 돌아갑니다. 자동 관제를 쓰는 경우 8초 동안 해당 항공기를 다시 자동 배정하지 않으며, 수동 배정은 바로 가능합니다.

배정 전에 양쪽 운항 경로를 검사합니다. 착륙 전 소형기는 활주로 뒤 첫 구간과 교차로를, 중형기는 추가 구간과 교차로까지 확보합니다. 항공기가 첫 이탈 구간을 빠져나갈 때까지 활주로를 점유하며 재사용 간격도 별도로 확인합니다. 유도로에서는 목적 노드와 구간을 동시에 확보합니다. 중형기는 정지한 선행기 주변에 더 큰 간격을 둡니다. 게이트는 출발기가 첫 유도로 구간을 완전히 빠져나간 뒤 해제됩니다.

그래프 경로 탐색은 A*를 사용합니다. 이동 거리, 방향 제한, 구간과 교차로 점유, 예상 대기, 혼잡을 고려합니다. 평상시에는 선정된 경로를 재사용하고, 막힌 경우 일정 간격과 시설 변경에 맞춰 다시 탐색합니다. 교착 구간은 빨간색으로 표시되며 대기 중인 두 항공편을 상태 줄에서 확인할 수 있습니다. 항공기가 진입했거나 확보한 구간의 철거는 거부합니다. 앞으로 사용할 경로는 안전한 대체 경로를 확인한 뒤 시설과 경로를 함께 변경합니다. 매 5편을 처리하면 확장 보상 하나를 선택합니다.

### 관제에서 설계로 전환

- 첫 항공편은 직접 배정하고 이륙을 허가합니다. 이후 **MENU → CONTROL POLICIES → AUTO DISPATCH**에서 자동 관제를 켜거나 끌 수 있습니다. 자동 관제 중에도 개별 항공편을 수동으로 배정할 수 있습니다.
- **PROTECT MEDIUM**은 마지막 중형 게이트를 보호합니다. 중형기가 접근하지 않고 소형기의 남은 시간이 짧으면 보호를 완화합니다. **QUICK TURNAROUND**는 양방향 이동 거리와 구간 혼잡을 고려해 예상 이동 비용이 가장 낮은 게이트를 고릅니다.
- 활주로 정책은 균형·착륙·이륙·긴급편 우선입니다. 누적 대기와 남은 체공 시간이 기본 정책에 가산되므로 우선순위 때문에 한 항공편을 무기한 미루지 않습니다.
- 지도 상단의 **HOLD / RWY QUEUE / TAXI**로 대기 슬롯과 병목 위치를 확인합니다. **WAVE**가 나타나면 여러 항공편이 짧은 간격으로 접근합니다. 공중 대기 슬롯이 차면 후속 항공기는 바깥에서 기다립니다.
- 매 5편의 처리 보상에서 현재 제공되는 선택지 중 하나를 고릅니다. 게이트 건설권, 유도로 자원, 서비스 단축, 공중 대기 슬롯, 활주로 점유 해제 후의 간격 단축이 번갈아 등장합니다. 기본 건설비는 유도로 1구간 1자원, 소형 게이트 8자원, 중형 게이트 12자원입니다.
- 대기열이 짧게 생겼을 때는 시간을 두고 회복할 수 있습니다. 교통 문제가 지속되면 운영 평가가 감소하며, 종료 화면은 누적 손실이 가장 컸던 병목과 개선 방향을 표시합니다.

### 시설 변경 전후 측정

1. **Menu → Traffic Measurements → Measure Baseline**에서 현재 배치로 게임 시간 60초를 기록합니다.
2. 우회로나 일방통행을 설치한 뒤 **Measure After Changes**로 같은 길이의 두 번째 구간을 기록합니다.
3. **Before / After**에서 처리 편수, 완료 유도로 구간, 항공기별 대기의 합계, 활주로 실점유율, 경로 탐색 호출 수를 비교합니다. 일시정지와 팝업 시간은 표본에 포함되지 않습니다. 게임을 재시작하거나 다시 불러오면 표본은 초기화됩니다. 연속 플레이의 두 구간은 유입 수요가 다를 수 있으므로 도착 파동도 함께 확인하세요.

앱 전환 후 돌아오면 같은 판의 일시정지 상태에서 재개할 수 있습니다. 최고 기록은 기기에 저장합니다. 햅틱은 기본값이 꺼짐이며 iPhone 플레이어에서 Apple의 선택 피드백을 사용합니다.

## 무한 모드 콘텐츠 확장

메인 메뉴의 **New Game**에서 공항을 직접 선택합니다. 새 게임의 기본 공항은 인천입니다. 확인 화면의 **Start**를 누를 때만 현재 진행이 바뀝니다.

| 공항 | 지도와 운영 차이 |
| --- | --- |
| ICN · 인천 | 평행 활주로 두 쌍 사이의 계류장과 활주로 간 횡단 거리 |
| KIX · 오사카 간사이 | 두 해상 부지에 걸친 평행 활주로와 섬 사이 이동 |
| FUK · 후쿠오카 | 도심 속 가까이 놓인 두 평행 활주로와 좁은 계류장 |
| HND · 도쿄 하네다 | 서로 다른 방향의 활주로와 만을 건너는 별도 활주로 |
| AMS · 암스테르담 스키폴 | 여러 방향의 활주로와 서쪽 외곽 폴더반까지 긴 이동 |
| LHR · 런던 히스로 | 남북으로 떨어진 두 동서 평행 활주로와 가운데 터미널 |
| SFO · 샌프란시스코 | 교차 활주로와 만을 낀 계류장. 교차하는 활주로에서는 한 번에 한 편만 움직일 수 있습니다. |
| HKG · 홍콩 | 매립 섬 위 세 평행 활주로. 북쪽 출발 활주로까지 지상 이동 거리가 깁니다. |
| CDG · 파리 샤를드골 | 터미널 북쪽과 남쪽에 평행 활주로가 두 개씩 있고 계류장이 넓게 퍼져 있습니다. |

실제 활주로 양 끝 좌표를 북쪽이 위인 동일 축척으로 투영합니다. 항공기의 이착륙 방향과 유도로 이동 시간은 이 투영을 따릅니다. 스테이지에 따라 화면에서 운용하는 활주로가 표시됩니다. 터미널과 해안선은 위치 관계를 살린 게임용 그림이고, 유도로와 게이트 연결은 건설 퍼즐에 맞춰 구성했습니다. 나만의 공항에는 별도 건설용 지도를 사용합니다.

좌표는 [OurAirports 공개 도메인 데이터](https://github.com/davidmegginson/ourairports-data)에서 추출했습니다. `Checks/Data/world-runways.csv`와 `python Checks/make_geographic_airports.py`로 지도와 좌표 설정을 재생성할 수 있습니다. 게임 실행 중에는 지도를 내려받을 필요가 없습니다.

상단에 10개 스테이지의 현재 번호와 목표가 표시됩니다. 착륙, 지상 서비스, 이륙을 마친 항공편은 한 편으로 집계합니다. 각 스테이지의 목표를 달성하면 같은 공항에서 다음 단계로 이어지며, 도착 간격이 점차 짧아집니다. 편수 목표를 채우면 추가로 필요한 운영 평가나 연결 게이트를 안내합니다. 점수와 최고 기록은 별도로 표시합니다.

| 스테이지 | 단계별 목표 · 누적 편수 | 추가 조건 및 운영 변화 |
| --- | --- | --- |
| 1. 지방 | 3편 · 3편 | 평가 72%, 연결 게이트 2개 |
| 2. 지역 | 4편 · 7편 | 중형기와 돌발 상황 시작 |
| 3. 지역 | 6편 · 13편 | 평가 76%, 연결 게이트 3개 |
| 4. 국제 | 5편 · 18편 | 대형 게이트와 대형기 선택 운항 |
| 5. 국제 | 5편 · 23편 | — |
| 6. 국제 | 4편 · 27편 | 평가 79%, 연결 게이트 4개 |
| 7. 허브 | 7편 · 34편 | — |
| 8. 허브 | 8편 · 42편 | — |
| 9. 허브 | 9편 · 51편 | — |
| 10. 허브 | 10편 · 61편 | 완료 후 무한 운영 |

현재 판의 성장 등급과 완료 편수로 스테이지를 결정합니다.

대형 게이트는 건설 자원 18이 필요합니다. 사용 가능한 대형 게이트가 있을 때만 대형기 수요가 들어오며, 대형기는 전용 규격의 게이트를 사용합니다.

### 후반 공항 시설

**ADD GATE → FACILITIES**에서 운영할 시설을 골라 건설할 수 있습니다. 공항은 터미널 A와 활주로 한 개로 시작합니다.

| 시설 | 잠금 해제 · 비용 | 운영 효과 |
| --- | --- | --- |
| 서쪽 터미널 B | 4단계 · 건설 자원 14 | 서쪽 게이트에 B 번호를 표시하고 향후 서비스 시간을 15% 단축 |
| 동쪽 터미널 C | 7단계 · 건설 자원 18 · B 필요 | 동쪽 게이트에 C 번호를 표시하고 향후 서비스 시간을 15% 단축 |
| 공항별 출발 활주로 | 8단계 · 건설 자원 26 | 활주로 진입점을 유도로 연결하면 착륙편과 출발편을 서로 다른 활주로에서 동시에 처리 가능 |

출발 전용 활주로를 열었다면 **TAXIWAY**의 노란 진입점을 기존 유도로에 연결하세요. 출발 준비 항공편에서 **AUTO RUNWAY**는 경로 혼잡과 활주로 대기를 고려하고, **TAKEOFF** 뒤에 표시된 번호는 해당 활주로로 직접 배정합니다. 건설한 터미널과 연결 상태, 운항 예약은 현재 판에서 관리합니다.

폭우, 안개, 활주로 점검, 우선 착륙 요청, 수요 급증, 지상 서비스 지연은 **게임 시간 28초 전에 예고**합니다. 긴급한 대기 항공편이 있거나 운영 여유가 부족하면 이벤트가 취소됩니다. 점검은 활주로가 비어 있을 때만 시작합니다. 서비스 지연은 이벤트 중 새로 시작한 서비스에 적용됩니다.

밸런스는 `AirportContent.cs`에서 부지·승급·수요·이벤트를, `AirportBalance.cs`에서 건설비·서비스·보상·평가를 조정합니다. 복수 활주로와 퍼즐·일일 도전·샌드박스·힐링 모드는 후속 단계에 남겨두었습니다.

## iPhone 터치와 복구

- 유도로를 격자에 맞춰 끌면 손가락 위쪽에 예상 비용이 표시됩니다. 손을 뗀 후 **Confirm**을 눌러야 자원이 차감됩니다. 게이트 설치와 유도로 철거도 같은 확인 단계를 거치며, 확정 시 비용과 점유 상태를 다시 검사합니다.
- 항공기·게이트·유도로 탭과 빈 지도 드래그를 구분합니다. UI에서 시작한 손가락은 지도 핀치에 참여하지 않습니다. 회전이나 앱 중단 시 진행 중인 조작과 건설 초안을 취소합니다.
- **Fit**은 Safe Area 안에 공항을 맞추고, 선택한 항공편이 있다면 **Locate**로 현재 위치를 찾습니다. 핀치 확대는 1–3배이며, 확대 중에도 대기와 혼잡 수치를 표시합니다.
- 햅틱은 **Menu → Haptics**에서 켤 수 있습니다. iOS에서만 배정, 건설, 잘못된 배정, 긴급 항공편, 보상, 기존 최고 기록 갱신에 짧게 반응합니다.
- 앱이 실행 중이면 다른 앱에서 돌아왔을 때 시계가 일시정지 상태에서 재생을 기다립니다. 앱 전환기에서 완전히 종료하면 새 게임부터 시작하며 최고 기록과 설정은 기기에 남습니다.

### iPhone 실기기 체크리스트

| 기기 또는 상황 | 확인 동작 | 통과 기준 |
| --- | --- | --- |
| 작은 iPhone SE급, 노치 모델, Dynamic Island 모델 | 각 기기에서 양쪽 가로 방향으로 교대 | 상·하단 버튼과 지도 라벨이 홈 인디케이터, 노치, Dynamic Island를 피하고 텍스트가 잘리지 않음 |
| 가로 방향 전환 | 드래그 도중 반대 방향으로 돌리기 | 제스처와 건설 초안이 취소되고 지도와 버튼이 새 Safe Area에 맞춰짐 |
| 탭과 드래그 | 항공기 선택, 게이트 배정, 시설 상세 열기, 빈 영역만 끌기 | 탭 대상이 일관되며 지도 이동이 배정을 실행하지 않음 |
| 두 손가락, UI에서 시작한 터치 | 지도에서 핀치, UI에서 시작해 지도 쪽으로 이동, 한 손가락만 먼저 떼기 | 지도 핀치만 작동하며 탭·건설·철거가 함께 실행되지 않음 |
| 건설·철거 | 비용을 확인하고 손을 뗀 뒤 취소, 확정, 빠른 연속 탭 | 손을 떼거나 취소한 시점에는 자원이 바뀌지 않고, 확정한 유효 조작만 한 번 적용됨 |
| 확대와 지도 끝 | 1–3배로 오가고, 확대 후 모서리로 끌기, Fit·Locate 사용 | 카메라가 부드럽게 움직이며 공항 범위 안에서 멈춤. 확대 상태에도 혼잡 수치가 보임 |
| 햅틱 켜기·끄기 | 배정, 건설, 실패, 긴급, 보상, 기록 갱신 실행 | 설정이 꺼져 있을 때 진동이 없고 켜면 지원되는 기기에서 짧게 반응함 |
| 전화·제어 센터·앱 전환 | 운항·드래그 중 각각 인터럽트하고 복귀 | 시계와 항공기가 멈추고 초안이 취소됨. 재생 후 경과가 정상 속도로 한 번만 진행됨 |
| 강제 종료 후 재실행 | 유도로 확정 직후 및 항공기 이동 중 앱 종료 | 메인 메뉴에서 New Game을 선택해 1단계부터 시작. 최고 기록과 설정은 유지됨 |

## 사운드와 iPhone 확인

- **Menu → Sound & Haptics**에서 음악, 환경음, 효과음, 햅틱을 각각 설정합니다. 선택은 앱 재실행 후에도 유지됩니다. 끈 음악·환경음 채널은 재생을 중단합니다.
- 배경 음악은 58.88초의 미니멀 피아노·신스 바탕과 같은 길이의 긴장음으로 구성됩니다. 두 음악 레이어는 같은 DSP 시점에 시작합니다. 항공기 대기, 혼잡 구간, 교착이 늘어나면 긴장음이 서서히 커지고, 안정되면 잦아듭니다. 바람과 먼 엔진 소리는 별도 환경음입니다.
- 접근, 착륙 허가, 게이트 배정, 착륙 완료, 서비스 완료, 이륙 완료, 유도로 건설, 확장, 보상, 혼잡, 최고 기록과 혼잡 해소 효과음을 포함합니다. 효과음은 최대 4개가 동시 재생되며, 실제 시간 기준 최소 0.16초 간격과 종류별 재생 제한을 적용합니다.
- 모든 음원은 `Checks/make_audio.py`에서 파형과 시드 노이즈를 합성한 원본입니다. NumPy와 FFmpeg의 Vorbis 인코더로 다시 생성할 수 있습니다. 외부 음원이나 별도 라이선스가 필요한 샘플은 들어 있지 않습니다.
- 앱이 백그라운드로 가거나 iOS가 시스템 오디오 인터럽트를 통지하면 루프 재생을 멈추고 대기 중인 효과음을 지웁니다. 자동 재개 권한이 없는 경우 재생 버튼이나 오디오 설정 조작 후 오디오 세션을 다시 활성화합니다. 앱이 앞에 있고 화면을 조작할 수 있는 동안에는 오디오 인터럽트와 별개로 운항과 터치 입력이 계속됩니다. 앱을 벗어나면 복귀 후 재생을 누를 때 운항을 재개합니다.

실기기에서는 **전화·Siri 호출 중 음악과 효과음이 멈추고 복귀 후 중복 재생되지 않는지**, **스피커↔Bluetooth 전환 후 두 음악 레이어가 맞물리는지**, **음소거 선택이 강제 종료 후 유지되는지**, **3배속에서 알림이 과하지 않은지** 확인하세요. 무음 모드와 기타 앱 오디오 혼합 동작은 Unity iOS 플레이어의 오디오 세션 설정과 함께 확인합니다.

## 성능과 품질 확인

**Menu → Control Policies → Device & Updates → Frame Rate**에서 60FPS 목표와 30FPS 절전 옵션을 선택합니다. 성능 검증, 기기별 체크리스트, Unity Profiler 연결과 측정 절차는 [PERFORMANCE.md](PERFORMANCE.md)에 있습니다.

## iOS 출시 준비

### Apple Developer 등록 전에 할 수 있는 작업

1. Mac의 Unity Hub에서 **6000.3.30f1 (Unity 6.3 LTS)** 및 같은 버전의 **iOS Build Support**를 설치하고 AirportFlowUnity를 엽니다. iOS 27 SDK로 빌드할 때는 Unity가 `UIScene` 시작 코드를 내보내는 버전을 사용합니다.
2. Xcode를 설치하고 한 번 실행하여 초기 구성 요소를 설치합니다. **Settings → Locations → Command Line Tools**에서 사용할 Xcode를 고릅니다. 터미널에서 `xcode-select -p`, `xcodebuild -version`, `xcrun --sdk iphoneos --show-sdk-version`으로 실제 선택된 도구를 확인합니다.
3. Unity의 **Tools → Airport Flow → iOS Settings**에서 홈 화면 이름(기본 **Airport Flow**, 가칭), 자신이 관리하는 역도메인 Bundle Identifier, 버전(기본 **1.0.0**)과 빌드 번호(기본 **1**)를 설정합니다. 예제 `com.airportflow.mobile`은 내보내기에서 거부됩니다. 새 업로드마다 빌드 번호를 올리세요. 출시 전 App Store Connect에서 이름 사용 가능 여부를 확인하고, 출시할 지역에서 상표도 별도로 검색합니다.
4. **Tools → Airport Flow → Prepare iPhone Build Profile**을 실행합니다. 이 메뉴는 **iPhone Device** 프로필을 준비하고 **Operations**가 첫 씬이 되도록 초기 구성합니다. **File → Build Profiles**에서 **iPhone Device → Switch Profile**을 선택하고 Scene List의 첫 활성 씬이 **Operations**인지 확인합니다. Unity 패치에서 자동 생성 API가 바뀌면 **Add Build Profile → iOS**로 직접 추가하고, **Operations**를 첫 씬으로 등록하고 프로젝트 Player Settings를 상속합니다.
5. **Project Settings → Player → iOS**에서 **iPhone Only**, **Device SDK**, **IL2CPP**, **ARM64**, **Metal**, **Landscape Left / Right**, **Full Screen**과 배포 대상 **iOS 15.0**을 확인합니다. iOS 15.0은 프로젝트의 기기 실행 하한이며 사용한 Unity 패치와 실기기에서 확인합니다. 제출용 SDK 요건은 별개입니다.
6. **Tools → Airport Flow → Export iOS Xcode Project**를 실행합니다. iOS 플랫폼 또는 프로필이 전환되면 가져오기가 끝난 뒤 같은 메뉴를 다시 실행합니다. 기본 출력은 **Builds/iOS**이고 비어 있지 않은 폴더는 덮어쓰지 않습니다. `AIRPORT_FLOW_IOS_OUTPUT`으로 다른 경로를 지정할 수 있습니다.
7. 출력된 폴더에 `.xcworkspace`가 있으면 그것을 열고, 없으면 **Unity-iPhone.xcodeproj**를 엽니다. Apple Developer Program에 등록하기 전에는 여기까지 준비할 수 있습니다. 아래 서명 및 배포 절차는 사용할 계정과 팀이 준비된 뒤 진행합니다.

### Apple SDK 제출 요건

Cloud에서 Apple 제출 요건 및 Unity iOS 호환성 페이지의 HTTPS 연결이 정책상 HTTP 403으로 응답했습니다. 현재 제출 최소 Xcode/SDK 버전과 해당 Unity 패치 조합은 이 작업에서 확정하지 않았습니다. Mac에서 출시 직전에 Apple의 제출 시작일과 최소 SDK를 확인하고, Apple의 Xcode 표에서 해당 SDK를 포함하는 Xcode를 고른 뒤, Unity 매뉴얼과 사용 패치의 iOS 수정 사항을 확인하세요. Xcode 내보내기는 선택된 iPhoneOS SDK가 있는지 검증하며, 공식 최소치를 확인한 뒤 `AIRPORT_FLOW_IOS_MIN_SDK`를 설정하면 그 값보다 낮은 SDK를 거부합니다. 아카이브도 아래 스크립트로 실제 빌드 SDK를 다시 확인하세요. [Apple 제출 요건](https://developer.apple.com/news/upcoming-requirements/) · [Apple Xcode 지원 표](https://developer.apple.com/support/xcode/) · [Unity 6.3 iOS 호환성](https://docs.unity3d.com/6000.3/Documentation/Manual/ios-requirements-and-compatibility.html) · [Unity 릴리스](https://unity.com/releases/editor/archive)

계정 없이 사용할 수 있는 배치 내보내기 예시입니다. Unity의 iOS Settings에서 먼저 식별자와 버전을 저장하세요. 확인한 제출 SDK 하한을 적용할 때는 실행 전에 위 환경 변수를 설정하세요.

```bash
UNITY_EDITOR="/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity"
AIRPORT_FLOW_IOS_OUTPUT="$PWD/Builds/iOS-device" \
"$UNITY_EDITOR" -batchmode -quit -buildTarget iOS -projectPath "$PWD" \
  -executeMethod AirportFlow.Editor.AirportFlowSetup.ExportIos \
  -logFile /tmp/airport-flow-ios.log
```

### 앱 아이콘과 시작 화면

- [앱 아이콘 원본](Assets/AirportFlow/Art/AppIcon.png)은 1024×1024 RGB PNG입니다. 남색 배경, 흰색 항공기, 아스팔트 활주로와 황색 유도로 선을 사용합니다. 바깥쪽은 iOS에서 마스킹합니다. 프로필 준비 시 빈 iOS 아이콘 슬롯을 채웁니다. 프로젝트에 직접 지정한 슬롯은 유지합니다. Unity **Player → iOS → Icon**과 내보낸 Xcode의 AppIcon 카탈로그에서 기본 아이콘과 1024×1024 원본을 확인하세요. [Apple 앱 아이콘 지침](https://developer.apple.com/design/human-interface-guidelines/app-icons)
- [시작 화면 마크](Assets/AirportFlow/Art/LaunchMark.png)는 512×512 투명 PNG입니다. 프로필 준비 시 iPhone 가로 시작 화면을 **Image and Background (Constant Size)**로 설정합니다. Unity **Player → iOS → Splash Image**에서 배경색과 표시 크기를 조정할 수 있습니다. 가로 양방향 콜드 스타트에서 화면 잘림과 게임 첫 화면 전환을 확인하세요. [Apple 시작 화면 지침](https://developer.apple.com/design/human-interface-guidelines/launching)
- 두 에셋은 `Checks/make_art.py`로 재생성합니다. 해당 스크립트는 다른 공항 아트도 재생성합니다.

### 개인정보 및 권한 검토

| 범위 | 현재 확인한 근거 | 제출 전 확인 |
| --- | --- | --- |
| 게임 C# 및 iOS 플러그인 | 콘텐츠 업데이트는 앱 저장 영역에, 최고 기록과 설정은 PlayerPrefs에 기록합니다. 네이티브 브리지는 오디오 인터럽트, 햅틱, 기기 열 상태를 처리합니다. 프로젝트 소스에서 계정, 광고, 위치, 연락처 기능을 찾지 못했습니다. 콘텐츠 확인은 공개 GitHub URL에 HTTPS GET 요청을 보냅니다. | 새 설치 후 비행기 모드로 새 판 시작과 설정 유지를 시험하고 권한 프롬프트와 실제 네트워크 동작을 확인합니다. |
| Unity 및 패키지 | 직접 의존성은 Input System 1.14.2, URP 17.3.0, uGUI 2.0.0 및 Unity 기본 Audio·ImageConversion·JSONSerialize·UI 모듈입니다. 선언에 Analytics, Ads, Authentication SDK가 없습니다. | 최초 가져오기가 끝나면 Package Manager와 생성된 `Packages/packages-lock.json`으로 전이 의존성을 기록합니다. 아카이브의 UnityFramework, 포함된 프레임워크·SDK, 매니페스트, 서명 요구와 실제 데이터 동작을 확인합니다. |
| 앱 자체 Privacy Manifest | `Assets/AirportFlow/Editor/PrivacyInfo.xcprivacy`의 `CA92.1`은 앱의 PlayerPrefs 접근에 대한 UserDefaults 사유입니다. 내보내기에서 앱 타깃에 포함하며 기존 선언을 보존합니다. | Xcode Organizer에서 **Generate Privacy Report**를 실행해 앱 및 SDK 선언을 종합합니다. Unity 런타임이 호출하는 Required Reason API와 SDK의 실제 처리를 검토합니다. 빈 앱 매니페스트 배열만으로 App Store 개인정보 응답을 확정할 수 없습니다. |

최종 빌드와 포함 SDK의 처리 내역을 근거로 App Store Connect의 **App Privacy** 응답을 작성하고 공개 개인정보 처리방침 URL을 준비하세요. 포함된 SDK가 Apple의 필수 매니페스트·SDK 서명 목록에 있는지도 확인합니다. 암호화 면제 값은 내보내기에서 강제로 삽입하지 않습니다. 최종 바이너리 및 포함 SDK를 검토한 뒤 App Store Connect에서 수출 규정 문항에 답하세요. [Apple 개인정보 공개](https://developer.apple.com/app-store/app-privacy-details/) · [Required Reason API](https://developer.apple.com/documentation/bundleresources/describing-use-of-required-reason-api) · [Apple SDK 요구 사항](https://developer.apple.com/support/third-party-SDK-requirements/) · [암호화 수출 규정](https://developer.apple.com/help/app-store-connect/manage-app-information/overview-of-export-compliance/)

### 계정 및 팀 준비 후 실기기·TestFlight

1. Xcode **Settings → Accounts**에서 계정을 추가합니다. **Unity-iPhone → Signing & Capabilities**에서 **Automatically manage signing**과 **Team**을 선택하고 Bundle Identifier를 Unity와 일치시킵니다. 배포용 식별자는 등록한 App ID와 동일해야 합니다. 등록 전에도 Xcode에 **Personal Team**이 표시되고 계정·기기 조건을 충족하면 개발용 실기기 실행을 시도할 수 있습니다. TestFlight는 유효한 Apple Developer Program 팀이 필요합니다.
2. iPhone을 연결하고 기기 신뢰 및 **Developer Mode**를 활성화합니다. Xcode에서 **Unity-iPhone** 스킴과 실제 iPhone을 고르고 **Product → Run**을 실행합니다. 앱 실행·종료·재시작, 설정 유지, 비행기 모드, 가로 화면 잘림, 터치·핀치, 전화·오디오 및 앱 전환, 장시간 프레임·메모리를 확인합니다. [실기기 및 성능 절차](PERFORMANCE.md)
3. 팀에서 등록한 App ID와 같은 Bundle Identifier로 App Store Connect 앱 레코드를 생성합니다. 향후 업로드마다 Unity 빌드 번호를 올려 다시 내보냅니다. Xcode에서 기기 빌드 대상(예: **Any iOS Device (arm64)**)을 선택하고 **Product → Archive**로 Release 아카이브를 생성합니다.
4. Organizer에서 아카이브의 개인정보 보고서와 서명 상태를 확인합니다. 아래 오프라인 검사도 실행합니다. `--minimum-sdk`는 공식 하한을 확인한 뒤 추가하세요.

   ```bash
   python3 Checks/check_ios_archive.py "/path/to/AirportFlow.xcarchive" \
     --bundle-id YOUR_REGISTERED_BUNDLE_ID --version 1.0.0 --build 1
   ```

5. Organizer에서 **Validate App**을 실행한 후 **Distribute App → App Store Connect → Upload**를 선택합니다. App Store Connect의 **TestFlight**에서 처리가 끝나면 수출 규정 질문에 답하고, 내부 테스트 그룹에 빌드를 추가합니다. 외부 테스트는 필요한 테스트 정보와 Beta App Review를 완료한 뒤 진행합니다. App Store 제출은 TestFlight 검증 후 스크린샷, 연령 등급, 심사 연락처, 개인정보 응답을 갖춘 뒤 별도로 진행합니다. [Apple TestFlight 개요](https://developer.apple.com/help/app-store-connect/test-a-beta-version/testflight-overview)
6. 암호, 인증서, 개인 키, 서명 프로필 및 App Store Connect API 키는 Xcode·Keychain과 팀의 보안 저장소에서 관리합니다. 프로젝트 또는 GitHub에 저장하지 않습니다.

## 검증과 프로젝트 구조

```bash
dotnet run --project Checks -c Release
"$UNITY_EDITOR" -batchmode -quit -projectPath "$PWD" \
  -executeMethod AirportFlow.Editor.AirportFlowVerification.Verify \
  -logFile /tmp/airport-flow-verify.log
```

| 경로 | 역할 |
| --- | --- |
| Assets/AirportFlow/Runtime/AirportModel.cs | Unity 독립 시뮬레이션, 상태 전환, 경로 탐색, 구간·교차로 예약 |
| Assets/AirportFlow/Runtime/AirportOperations.cs | 자동 관제, 수요 파동, 병목 진단, 보상 |
| Assets/AirportFlow/Runtime/AirportTraffic.cs | 상태 전환 규칙, 이탈 예약, 안전 간격, 60초 비교 표본 |
| Assets/AirportFlow/Runtime/AirportBalance.cs | 도착 주기, 건설비, 수용량, 보상 효과 등 튜닝 값 |
| Assets/AirportFlow/Runtime/AirportSession.cs | 고정 스텝, Input System, Safe Area, 앱 수명 주기, 로컬 설정 |
| Assets/AirportFlow/Runtime/AirportMap.cs | SpriteRenderer 지도, 항공기 이동 렌더링, 오브젝트 풀 |
| Assets/AirportFlow/Runtime/AirportHud.cs | uGUI 관제 화면과 대화상자 |
| Assets/AirportFlow/Editor | Scene·Prefab·URP 자동 구성, iOS 내보내기, 배치 검증 |
| Assets/AirportFlow/Plugins/iOS | 옵션 햅틱 브리지 |
| Assets/AirportFlow/Resources/AirportFlow | 자체 제작 공항 및 항공기 이미지 |
| Checks | .NET 8 시뮬레이션 검증 및 Pillow 아트 재생성 스크립트 |

실행한 검증은 .NET 시뮬레이션입니다. 게이트·활주로의 배타적 점유, 착륙부터 이륙까지, 유도로 건설·철거 제한, 일방통행, 우회로 교착 해소, 보상, 운영 종료와 진행 중 스냅샷 복구를 확인했습니다. 세 시드에서 관제와 시설 확장을 자동으로 수행한 회귀 테스트는 게임 시간 약 14.0~16.0분, 45~53편 처리로 끝났습니다. 통제한 시나리오에서는 동일한 두 게이트와 수요로 60초 동안 측정했을 때 우회로 추가 전 0편, 추가 후 2편을 처리했고, 항공기 누적 대기가 120.1초에서 1.1초로 줄었습니다. 같은 항공기와 게이트를 사용한 긴 우회 경로는 직접 경로보다 유도로 이동이 약 14.4초 길었습니다. Cloud의 Linux 환경에 Unity Editor와 Xcode가 없어 Unity 컴파일·Play Mode, Xcode 내보내기·서명 및 iPhone 성능은 검증하지 못했습니다. UI는 영어이며 iPadOS와 Android 빌드 및 검증은 후속 범위입니다.

### 안정화 후 로컬 확인 순서

1. Unity Hub로 프로젝트를 연 뒤 콘솔에서 패키지 해석과 스크립트 컴파일을 확인합니다. 버전과 의존성은 이번 작업에서 변경하지 않았습니다.
2. **Setup Game**을 두 번 실행해 Operations의 카메라, Canvas, EventSystem, 활주로 및 Prefab 참조가 중복되지 않는지 확인합니다. 배치 검증은 위 명령을 사용합니다.
3. Play Mode에서 A1에 항공편을 배정하고 서비스 완료 뒤 이륙을 허가합니다. 출발한 항공기가 A1을 완전히 비우면 다음 항공편에 같은 게이트를 재배정합니다. 착륙을 예약한 뒤 유일한 출발 구간을 철거하려 하면 거부되어야 합니다.
4. 보상 팝업이 뜨는 순간과 터치가 겹쳐도 건설이나 배정이 실행되지 않는지 확인합니다. iPhone에서는 핀치 중 한 손가락을 먼저 떼고, 손가락을 바꿔 잡고, 목록 항공편이 바뀌는 동안 탭을 놓는 경우도 확인합니다.
5. 1·2·3배속에서 앱 전환 후 복귀하면 일시정지되며, 재생 버튼을 누르기 전까지 시계가 멈춰 있어야 합니다. 착륙 중과 택시 중 다른 앱을 열고 돌아왔을 때 진행이 유지되는지 확인하고, 완전히 종료한 뒤에는 새 판부터 시작하는지 확인합니다.
6. 종료 화면에서 **PLAY AGAIN**을 반복해 새 세션은 초기 공항과 점수로 시작하고 최고 기록은 유지되는지 확인합니다.
7. **iPhone Device** 프로필의 첫 사용 씬이 Operations인지 확인하고 Xcode 프로젝트를 내보냅니다. 기기에서 양방향 가로 회전, Safe Area와 실제 탭·드래그·핀치 동작을 점검합니다.

Cloud의 .NET 검증에는 정상 운항 외에 출발 경로 보호, 공유 게이트 해제·재배정, 중복 점수 방지, 연결이 끊긴 항공기의 복구, 잘못된 착륙 상태 저장 거부, 여러 새 세션, 자동 관제, 활주로와 게이트 정책 비교, 보상, 수요 파동이 포함됩니다. Unity API 수준의 컴파일, 프리팹의 실제 로드 및 터치 동작은 Mac에서 추가로 확인해야 합니다.
