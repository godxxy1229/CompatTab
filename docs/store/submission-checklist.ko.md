# CompatTab 스토어 제출 체크리스트

Chrome 웹 스토어에 미게시 초안을 등록했습니다. GitHub에 Windows 프로그램과 전체 소스를 배포합니다. 스토어 심사와 게시는 별도 단계입니다.

## 1. 제출 전에 결정할 값

| 항목 | 현재 상태 |
| --- | --- |
| 스토어 확장 ID | bhekndcladimmpioiinnpjlcofeoeiio |
| 배포 버전 | 확장 1.1.2, Windows 1.1.0 |
| 서명된 설치 파일 주소 | [GitHub Releases](https://github.com/godxxy1229/CompatTab/releases/download/v1.1.0/CompatTab-Setup.exe) |
| 게시자 이름 | I-Movement Co., Ltd. 코드 서명과 타임스탬프 확인 완료 |
| 개인정보처리방침 주소 | [PRIVACY.md](https://github.com/godxxy1229/CompatTab/blob/main/PRIVACY.md) |
| 지원 문의처와 홈페이지 | [Issues](https://github.com/godxxy1229/CompatTab/issues) · [GitHub](https://github.com/godxxy1229/CompatTab) |
| 심사용 테스트 페이지 | docs/demo/index.html 준비 완료. 공개 주소는 배포 후 [테스트 안내](review-instructions.md)에 기입 |

## 2. 이름과 상표

- [x] [Microsoft 앱 상표 지침](https://www.microsoft.com/en-us/legal/intellectualproperty/trademarks)과 [스토어 사칭 및 지식재산 정책](https://developer.chrome.com/docs/webstore/program-policies/impersonation-and-intellectual-property)을 확인했다.
- [x] 제목을 CompatTab – 구형 웹사이트 뷰어로 변경했다. 호환 기술은 설명에서만 안내하고 상표 귀속을 표기했다. 스토어 스크린샷은 독자적인 아이콘과 사이트 확인 화면을 사용한다.
- [x] 다섯 언어의 설명에 비공식 프로그램이라는 문구가 있다.
- [x] 아이콘과 이미지에 Microsoft, Internet Explorer, Google 로고를 사용하지 않았다.

## 3. 확장 ID와 패키지

- [ ] 개발자 계정의 약관, 인증, 등록비, 게시 권한을 계정 소유자가 확인했다.
- [x] 게시하지 않은 초안에서 확장 ID와 공개 키를 확인했다.
- [x] 확장, Windows 프로그램, 설치 프로그램, 테스트가 모두 같은 ID를 사용한다.
- [x] 개발용 임시 ID가 배포 파일에 남아 있지 않다.
- [x] 확장 ZIP 최상위에 `manifest.json`이 있고 실행 파일, 테스트 자료, 서명 자료가 없다.
- [x] 권한이 `activeTab`과 `nativeMessaging` 두 가지뿐이다.
- [x] 제목과 요약이 다섯 언어의 `messages.json` 및 [등록 문구](listing)와 같다. 요약은 132자 이내다.

빌드와 패키지 작성 방법은 [BUILD.md](../../BUILD.md)를 따릅니다.

## 4. Windows 설치 파일

- [x] 최종 ID를 넣고 빌드한 뒤 `CompatTab.exe`, `CompatTab-Setup.exe` 순서로 서명했다.
- [x] 두 파일의 게시자, 서명 유효성, SHA-256, 타임스탬프를 확인했다.
- [x] 설치 후 `%LOCALAPPDATA%\Programs\CompatTab`에 있는 실행 파일의 서명도 확인했다.
- [x] 공개 파일에 실제 장비 주소, 계정, 로컬 경로, 개인 키가 없다.
- [x] MIT 라이선스와 원저작자 고지가 소스와 배포본에 들어 있다.
- [x] 로그인하지 않은 브라우저에서 설치 파일을 받아 체크섬과 서명을 다시 확인했다.
- [x] 확장의 다운로드 주소, 게시자 이름, 최소 호환 버전이 실제 파일과 일치한다.

## 5. 스토어 등록정보

- [ ] 다섯 언어의 상세 설명을 입력했다. [한국어](listing/ko.md), [영어](listing/en.md), [일본어](listing/ja.md), [중국어 간체](listing/zh_CN.md), [중국어 번체](listing/zh_TW.md)
- [ ] 첫 문장에 Windows 전용이며 연결 프로그램을 별도로 설치해야 한다고 적혀 있다.
- [ ] 카테고리를 정했다. 제안은 **도구**(Tools)다.
- [ ] 언어별 스크린샷을 1~5장 등록했다. 크기는 1280×800 또는 640×400이고 모서리 둥글림이나 여백이 없다.
- [ ] 스크린샷은 실제 제품 화면이며 실제 장비 주소, 계정, 영상이 없다.
- [ ] 탭 안의 뷰어, 문서 모드, 이동과 팝업 제어처럼 확장이 직접 제공하는 기능을 보여 준다.
- [ ] 스토어 아이콘은 128×128 PNG다. 정사각형 그림은 96×96으로 두고 사방에 16픽셀의 투명 여백을 넣었다.
- [ ] 선택 항목인 작은 프로모션 이미지를 등록한다면 440×280이다.
- [ ] 지원 문의처와 홈페이지가 실제로 열린다.

## 6. 개인정보와 권한

- [ ] [개인정보 답변](privacy-disclosure.md)을 최종 빌드와 비교한 뒤 입력했다.
- [ ] 설치와 다운로드 화면에서는 동의를 요구하지 않는다. 연결 확인 후 주소 사용 안내와 **CompatTab으로 열기** 버튼이 함께 표시되고, 처음 이 버튼을 눌러야 주소를 전달한다.
- [ ] 확장의 localStorage에는 `confirmed.v1` 값 `1`만 저장되고 사이트 정보가 없다.
- [ ] `confirmed.v1` 저장 사실이 개인정보처리방침, 스토어 답변, 다섯 언어의 상세 설명에 적혀 있다.
- [ ] 연결 프로그램 확인과 업데이트 안내 단계에서는 주소를 전달하지 않는다.
- [ ] [PRIVACY.md](../../PRIVACY.md)에서 미리보기 상태 문구를 지우고 시행일과 문의처를 넣었다.
- [ ] 개인정보처리방침, 스토어 답변, 확장 안내 문구의 내용이 서로 같다.
- [ ] 데이터 사용 인증 항목은 제출 책임자가 직접 확인했다.

## 7. 심사 자료와 테스트

- [ ] [심사 및 테스트 안내](review-instructions.md)의 이중 꺾쇠 값을 모두 실제 값으로 바꿨다.
- [ ] 계정이나 특수 장비 없이 심사 순서를 끝까지 따라 했다.
- [ ] 같은 문서의 출시 테스트 표를 모두 실행하고 결과를 기록했다.
- [ ] 확장이 단순 설치 도우미로 보이지 않도록 뷰어 제어 기능을 설명했다. [최소 기능 정책](https://developer.chrome.com/docs/webstore/program-policies/minimum-functionality)도 확인했다.

## 8. 일부 공개

- [x] README와 다섯 언어 사용 설명서에서 로컬 미리보기 문구를 정리했다.
- [ ] 외부 제출에 대한 소유자 승인을 받았다.
- [ ] 공개 범위를 **일부 공개**로 설정했다. 링크를 아는 사람은 누구나 설치할 수 있다.
- [ ] 심사 후 수동으로 게시하도록 설정했다.
- [ ] 승인 후 새 Windows PC에서 스토어 링크로 설치, 사용, 업데이트, 제거를 다시 확인했다.

## 9. 전체 공개

- [ ] 일부 공개판에서 필수 기능 실패, 주소 노출, 다른 앱의 등록 손상, 서명 불일치가 없었다.
- [ ] 전체 공개에 대한 별도 승인을 받았다.
- [ ] 같은 스토어 항목과 ID를 유지한 채 공개 범위를 바꿨다.
- [ ] 공개 후 설치 링크, 문의처, 언어별 검색 결과를 확인했다.

## 이후 필수 업데이트 순서

1. 새 Windows 설치 파일을 서명해 먼저 공개합니다.
2. 다운로드, 서명, 설치를 확인합니다.
3. 최소 호환 버전을 올린 확장을 제출합니다.

문제가 발견되면 해당 버전의 배포를 중단합니다. 보안 문제 때문에 올린 최소 버전은 다시 낮추지 않습니다.
