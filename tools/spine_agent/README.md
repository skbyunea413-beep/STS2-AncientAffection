# spine-agent

AI 에이전트가 Spine 4.2 리그를 **보고, 재고, 고치고, 검사**하게 해 주는 명령줄 도구이자 MCP 서버입니다. 공식 Spine 4.2 런타임으로 포즈를 계산하므로 제약(IK, 트랜스폼, 패스)과 물리까지 게임과 같은 결과가 나옵니다. 파일 형식을 바꿀 때만 Spine 에디터가 필요하고, 나머지는 에디터 없이 동작합니다.

에이전트용 사용 설명은 [SKILL.md](SKILL.md)에 있습니다(영문, 스킬 형식).

## 설치

Node.js 18 이상이 필요합니다. 이 폴더에서 한 번 실행합니다.

```powershell
npm ci
```

영상(`video`)에는 ffmpeg가, 형식 변환(`editor`)에는 Spine 에디터가 추가로 필요합니다. 에디터가 기본 위치에 없으면 환경 변수 `SPINE_EDITOR`에 실행 파일 경로를 넣습니다.

## 할 수 있는 일

| 명령 | 하는 일 |
| --- | --- |
| `info` | 애니메이션, 본 트리, 슬롯과 그림, 제약 목록. 이름 검색 |
| `parts` | 리그의 모든 그림을 슬롯·어태치먼트·본 이름과 함께 한 장으로 |
| `render` | 한 포즈, 클립 전체 스트립, 잔상을 PNG로. 본 이름, 좌표 격자, 궤적 표시 |
| `video` | 사람이 볼 mp4/gif/webm |
| `pose` | 한 시점의 본 월드 좌표·방향·끝점, 로컬 값, 그리는 순서, IK 도달 여부 |
| `sample` | 클립 동안 값이 움직인 범위, 최댓값 시각, 최고 속도 |
| `edit` | 작업 목록(JSON)으로 편집: 키, 포즈, 레이어, 타이밍, 월드 좌표 목표, 그림 교체, 그리는 순서, 새 본·슬롯·그림 |
| `check` | 루프 이음매, 닿지 않는 IK, 없는 그림, 먼 쪽으로 도는 회전, 한 프레임 튐, 뻣뻣함 지표 |
| `diff` | 두 리그 비교: 추가·삭제된 것, 클립마다 어떤 본이 언제 얼마나 달라졌는지 |
| `editor` | `.skel` ↔ `.json` ↔ `.spine` 변환, 아틀라스 풀기·묶기 (에디터 필요) |

```powershell
node cli.mjs info fool.skel
node cli.mjs render fool.skel --anim attack --frames 8 -o strip.png
node cli.mjs render fool.skel --anim idle_loop --time 1 --labels "arm_*,hand_*" --grid -o pose.png
node cli.mjs edit fool.json ops.json -o fool_new.json --look result.png
node cli.mjs check fool_new.json --anim bow --baseline fool.json
node cli.mjs editor convert fool_new.json fool_new.skel
```

## 에이전트에 연결하기

- **스킬로 설치**: 아래 명령이 이 PC에 있는 에이전트의 스킬 폴더마다 `spine-agent`를 설치합니다. 대상은 Claude Code(`~/.claude/skills`), Codex(`~/.codex/skills`), Antigravity/Gemini(`~/.gemini/config/skills`), 공용 폴더(`~/.agents/skills`) 가운데 존재하는 곳입니다. 설치본의 `SKILL.md`에는 실제 경로가 적혀 들어갑니다. 도구를 고친 뒤 다시 실행하면 설치본이 갱신됩니다.

```powershell
node install_skill.mjs
```

  다른 위치에 넣으려면 `node install_skill.mjs <스킬 폴더>`, 어디에 들어갈지만 보려면 `node install_skill.mjs --list`를 씁니다.
- **셸을 쓸 수 있는 그 밖의 에이전트**: `node <이 폴더>/cli.mjs ...`를 그대로 호출합니다. `SKILL.md`를 읽히면 됩니다.
- **MCP 클라이언트**(Claude, Antigravity 등): 아래 항목을 설정에 넣습니다. 그림은 응답에 바로 포함됩니다.

```json
{
  "mcpServers": {
    "spine-agent": { "command": "node", "args": ["<이 폴더의 절대 경로>/mcp.mjs"] }
  }
}
```

## 검증한 것

- `node test/run.mjs`: 그림 없는 가상 리그로 32개 항목(커브 계산이 런타임과 일치하는지, 각 편집 작업의 결과, 실패 시 아무것도 쓰지 않는지, 명령줄, MCP)을 확인합니다.
- `node dev/smoke_all.mjs <폴더>`: `<이름>/<이름>.skel` 구조의 폴더를 통째로 불러와 그리고 검사합니다. STS2 0.111 리그 147개(클리핑 36, 패스 27, 물리 19, 시퀀스 12 포함)가 9초에 오류 없이 통과했습니다.
- 편집한 JSON을 Spine 4.2.43 에디터로 `.skel`로 변환한 뒤 다시 읽어, 원래 JSON과 움직임이 같은지 `diff`로 확인했습니다.

## 한계

- Spine 4.2 데이터만 읽습니다.
- 편집은 JSON에서만 됩니다(`.skel`은 `editor convert`로 바꾼 뒤).
- 메시 정점·가중치·디폼 키, 패스 제약 키, 알파 외의 색 키, 스킨 편집, 본·슬롯 삭제와 이름 바꾸기는 지원하지 않습니다. 이런 작업은 Spine 에디터에서 합니다.
- 렌더는 소프트웨어 방식입니다. 투명 배경 위의 곱하기 블렌드는 근사입니다.
- `check`는 기계적인 문제만 찾습니다. 움직임이 좋아 보이는지는 그림을 봐야 압니다.
