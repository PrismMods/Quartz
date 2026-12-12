<p align="center">
  <a href="README.md">🇺🇸 English</a> |
  <a>🇰🇷 한국어</a> |
  <a href="CREDITS.md">⭐️ Credits</a>
</p>
<div align="center">
<p>
    <img src="https://capsule-render.vercel.app/api?type=waving&color=C8BEB2&height=300&section=header&text=Quartz&fontSize=90&animation=fadeIn&fontAlignY=38&desc=An%20all%20in%20one%20mod%20for%20A%20Dance%20of%20Fire%20and%20Ice.&descAlignY=55&descAlign=62%22"/>
</p>

[![최신 릴리스](https://img.shields.io/github/v/release/PrismMods/Quartz?include_prereleases&sort=date&label=release&logo=github)](https://github.com/PrismMods/Quartz/releases/latest)
[![다운로드](https://img.shields.io/github/downloads/PrismMods/Quartz/total?logo=github&label=downloads)](https://github.com/PrismMods/Quartz/releases)
[![스타](https://img.shields.io/github/stars/PrismMods/Quartz?logo=github)](https://github.com/PrismMods/Quartz/stargazers)
[![디스코드](https://img.shields.io/discord/1499236885409566891?logo=discord&logoColor=white&label=Discord&color=5865F2)](https://discord.gg/mAzAghu5Xq)
</div>

> [!NOTE]
> 릴리스에는 두 가지 빌드가 포함되어 있습니다. **`Quartz.zip`** 은 MelonLoader 빌드이고, **`QuartzUmm.zip`** 은 UnityModManager 빌드입니다 (NeoUMM도 이 빌드를 사용합니다). 두 빌드 모두 같은 인게임 uGUI 메뉴를 탑재하고 있으며 **UMM 전용 빌드는 IMGUI 설정 패널을 사용하지 않습니다**.

## 설치

> [!NOTE]
> 막히는 단계가 있다면 게임 폴더를 찾는 방법까지 자세히 설명한 [설치 가이드(영어)](https://quartzz.xyz/docs/install/)를 확인하세요.

### 윈도우

1. 게임을 종료하고 [NeoUMM](https://github.com/modlist-org/NeoUMM/releases/latest/download/NeoUMM-Setup-windows-x64.exe)을 다운로드해 실행하세요. 'Windows의 PC 보호' 창이 뜨면 **추가 정보**, **실행**을 차례로 누르세요.
2. NeoUMM을 열고 A Dance of Fire and Ice 옆의 **이 게임**을 누르세요.
3. 바뀌는 내용을 확인하고 동의란에 체크한 뒤 **NeoUMM으로 옮기기**를 누르세요.
4. **모드 관리로**를 누르고 **탐색**에서 Quartz를 검색해 **설치**를 누르세요.
5. 스팀에서 게임을 실행하고 `Alt+K`를 누르세요.

### 윈도우 (MelonLoader)

MelonLoader를 쓰고 싶을 때만 이 방법을 사용하세요. NeoUMM이 더 쉽습니다.

1. [MelonLoader 설치 프로그램](https://github.com/LavaGang/MelonLoader.Installer/releases/latest)을 실행하고 A Dance of Fire and Ice를 누른 뒤 **Install**을 누르세요.
2. [`Quartz.zip`](https://github.com/PrismMods/Quartz/releases/download/latest-stable/Quartz.zip)을 다운로드하고 여세요.
3. 스팀에서 게임을 우클릭하고 **관리 → 로컬 파일 보기**를 누르세요. 게임 폴더가 열립니다.
4. zip 안의 `Mods`와 `UserData` 폴더를 게임 폴더로 끌어다 놓으세요.
5. 스팀에서 게임을 실행하고 `Alt+K`를 누르세요.

### 맥, 리눅스

1. [Celestine Client](https://github.com/sbrothers7/CelestineClient/releases/latest)를 다운로드하고 여세요. 맥에서는 처음 열 때 차단됩니다. **완료**를 누른 뒤 **시스템 설정 → 개인정보 보호 및 보안**에서 **그래도 열기**를 누르세요.
2. **MelonLoader**를 누르세요. 스팀 시작 옵션도 함께 설정됩니다.
3. **Browse Mods**를 누르고 Quartz를 찾아 **Install**을 누르세요.
4. 스팀에서 게임을 실행하고 `Alt+K`(맥은 `Option+K`)를 누르세요.

> [!WARNING]
> 맥에서는 폴더를 직접 끌어다 놓지 마세요. Finder에서 **대치**를 누르면 폴더 전체가 교체되어 다른 모드가 사라집니다. [설치 가이드](https://quartzz.xyz/docs/install/#add-the-zip-by-hand-on-macos-or-linux)에 Quartz만 추가하는 명령어가 있습니다.

## 설치 — UnityModManager

0. UnityModManager가 얼불춤에 설치되어 있는지 확인하세요.
1. [최신 릴리스](https://github.com/PrismMods/Quartz/releases/latest)에서 `QuartzUmm.zip`을 다운로드 하세요.
2. UMM 앱에서 '모드 설치' 클릭 후 `QuartzUmm.zip`을 선택하거나 압축 해제 후 `Quartz` 폴더를 UMM 모드 폴더로 직접 이동하세요.
3. 끝! (인게임 메뉴는 지정된 단축키로 열 수 있으며 UMM 설정 화면에서는 접근할 수 없습니다).

> [!NOTE]
> 설정, 언어, 폰트, 프리셋, 내려받은 레벨은 모두 `Quartz/UserData/` 안에 저장되며, 모드 폴더에는 `QuartzUmm.dll`과 `Info.json`만 남습니다. 이전 빌드에서 업데이트하면 기존 데이터가 다음 실행 때 자동으로 `UserData/`로 옮겨지므로 따로 할 일은 없습니다.

> [!WARNING]
> 맥에서는 폴더 전체를 덮어 씌워버리기 때문에 각 파일을 수동으로 옮겨야 합니다.

## 알아 두세요

- **비공식 프로젝트.** Quartz 프로젝트는 7th Beat Games가 만들지 않았으며, 제휴 관계도 없습니다.
- **안정성.** 모드와 모드 로더는 게임을 튕기게 하거나 불안정하게 만들 수 있습니다. 게임이 업데이트되면 모드 로더를 제거하고, 사용하는 모드가 새 버전을 지원할 때 다시 설치하세요.
- **AI 사용 비중 높음(Major AI use).** 이 프로젝트의 코드와 문서 상당 부분을 AI 도구로 작성했습니다. 방향 결정, 검토, 테스트는 사람이 합니다.

## 특별후원자들
<table>
  <tbody>
    <tr>
      <td align="center" valign="top" width="14.28%"><img src="https://cdn.discordapp.com/avatars/1056056739734233189/a1480d6fddb9339810c858d2b74484d4.webp?size=1024" width="100px;" alt="Refreshin"/><br /><sub><b>개운</b></sub></a><br /><a>🔥</a></td>
    </tr>
  </tbody>
</table>

## 스크린샷

![메인 메뉴](readme/mainmenu.png)
![크레딧](readme/credits.png)
![게임플레이](readme/ingame.png)

<a href="https://www.star-history.com/?repos=PrismMods%2FQuartz&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=PrismMods/Quartz&type=date&theme=dark&legend=top-left&sealed_token=0z2fKEOscuETx77g_pahKCXk2pq9kb2k02w_yGKj6QWpw_3xyRYOOw37sPiXFqOMAaEWe-yYfIkDcad_ZX5PgYsArOlVTU429gHT7ZghnS0Tc3iL6zsiHQ" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=PrismMods/Quartz&type=date&legend=top-left&sealed_token=0z2fKEOscuETx77g_pahKCXk2pq9kb2k02w_yGKj6QWpw_3xyRYOOw37sPiXFqOMAaEWe-yYfIkDcad_ZX5PgYsArOlVTU429gHT7ZghnS0Tc3iL6zsiHQ" />
   <img alt="Star History Chart" src="https://api.star-history.com/chart?repos=PrismMods/Quartz&type=date&legend=top-left&sealed_token=0z2fKEOscuETx77g_pahKCXk2pq9kb2k02w_yGKj6QWpw_3xyRYOOw37sPiXFqOMAaEWe-yYfIkDcad_ZX5PgYsArOlVTU429gHT7ZghnS0Tc3iL6zsiHQ" />
 </picture>
</a>
