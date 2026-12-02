# 민감한 약어(비밀번호 등) 처리 방식 시장 조사

- 조사일: 2026-11-23
- 배경: 1Password 마스터 비밀번호를 Breevy 약어로 써 왔는데, 새 앱은 `pws` 폴더를 가져오지 않아 불편해짐
- 질문: 약어 앱들은 사용자가 민감한 텍스트를 약어로 다루려 할 때 어떻게 대응하나?

## 대응 방식 5가지

| 유형 | 대표 | 방식 | 한계 |
|---|---|---|---|
| **1. 넣지 말라고 안내** | TextExpander, Typinator, (Espanso) | "보안용 앱이 아니다. 비밀번호·주민번호는 비밀번호 관리자에 두라". 약어 파일은 사실상 평문, PC 계정 보안(디스크 암호화)에 맡김 | 사용자가 결국 평문으로 넣는 일을 막지 못함 |
| **2. 앱 안에서 암호화** | PhraseExpress | 약어 파일(폴더)에 비밀번호를 걸면 AES-256으로 암호화. 클라우드 동기화해도 암호화된 채로 감 | 비밀번호를 걸기 **전의 백업은 평문으로 남음**. 공유하면 모두가 같은 비밀번호를 알아야 하고 나중에 못 바꿈 |
| **3. 비밀번호 관리자가 약어 기능 제공** | 1Password Secure Snippets | 1Password 금고 안에 약어를 저장(종단 간 암호화), 단축키·검색으로 입력 | **Mac 전용** 실험 기능, Windows 미지원, 2026년 현재 적극 개발 중단 |
| **4. 비밀번호 관리자의 자동 입력(Auto-Type)** | KeePass, 1Password(Windows 실험 기능) | 전역 단축키를 누르면 지금 창 제목과 맞는 항목을 찾아 키 입력으로 넣음. KeePass는 키로거 대비로 입력 순서를 섞는 기능(TCATO)도 있음 | 창 제목을 속이면 엉뚱한 창에 입력될 위험. 일부 Windows 보안 창은 관리자 권한 필요 |
| **5. 운영체제가 비밀번호 칸을 보호** | macOS Secure Input | 비밀번호 입력 칸에서는 약어 앱이 키를 아예 못 봄 → 비밀번호 칸에서 약어가 안 바뀜 | Windows에는 같은 장치가 없음 (약어 앱이 비밀번호 칸의 키도 볼 수 있음) |

참고: 암호화 전용 메모 앱(예: Snippet: Secure Text Vault, iOS/Mac)은 분류 단위로 AES-GCM 암호화하고 키를 iCloud 키체인에 둔다.

## 정리

- **업계 다수의 입장은 1번**: 약어 앱에 비밀을 넣지 말고 비밀번호 관리자를 쓰라.
- 그래도 수요가 있어 **2번(앱 내 암호화)이나 3·4번(비밀번호 관리자 쪽 기능)** 으로 대응한다.
- 공통 교훈:
  - 암호화를 나중에 켜도 **예전 백업·클라우드 사본은 평문으로 남는다** (PhraseExpress 문서가 명시)
  - 비밀을 여는 열쇠를 또 비밀번호로 만들면 **"그 비밀번호는 어디 두나"** 문제가 반복된다
  - Windows에서는 약어 앱이 모든 키를 볼 수 있으므로, 앱 스스로 키를 저장·기록하지 않는 것이 기본 신뢰 조건이다 (한글 악어는 최근 32글자만 메모리에 두고 기록하지 않음)

## 한글 악어에 적용한다면 (후보)

| 안 | 내용 | 장점 | 단점 |
|---|---|---|---|
| A. 지금처럼 거부 | 비밀번호 의심 약어는 가져오지 않고, 비밀번호 관리자 + Windows Hello 안내 | 가장 안전, 만들 것 없음 | 시동 때 마스터 비밀번호 입력 불편 그대로 |
| B. **이 PC 전용 보안 약어** | Windows 로그인으로 암호화(DPAPI). 클라우드 약어 파일·백업에 넣지 않음, 편집 화면에서 ●●●로 가림, 로그에 안 남김 | 평문 대비 크게 안전, 매번 따로 입력할 비밀번호 없음 (Windows Hello 잠금 해제와 비슷한 수준) | Windows 계정에 들어온 사람은 쓸 수 있음. PC마다 따로 등록 |
| B+. B에 **Windows Hello 확인** 추가 | 보안 약어를 칠 때마다 지문·얼굴·PIN 확인 창을 띄운 뒤 입력 | 자리를 비운 사이 남이 쳐도 입력 안 됨 | 매번 확인 한 번 (몇 초) |
| C. 비밀문구로 잠근 보안 폴더 | PhraseExpress처럼 비밀문구로 암호화, 클라우드 동기화 가능 | 두 PC 공유 가능 | 앱 시작마다 비밀문구 입력 → 마스터 비밀번호 문제가 그대로 반복 |

사용자 상황(Windows 시동 때 1Password 마스터 비밀번호)에는 **B+가 편리함과 안전의 균형이 가장 좋다.** 1Password 자체의 Windows Hello 잠금 해제와 비슷한 방식이다.

## 결정 (2026-11-23)

- **A안 유지: 보안 약어는 만들지 않는다.** 1Password 마스터 비밀번호는 사용자가 외워서 쓴다.
- 대신 경고를 넣는다:
  1. 설정 화면의 "약어 파일" 칸: 약어 파일·백업은 평문이며 클라우드에도 그대로 올라간다는 경고
  2. 편집 화면에서 **새 약어를 만들 때**: 민감한 정보를 넣지 말라는 경고 줄
  3. **저장할 때** 비밀번호처럼 보이면(가져오기 때와 같은 판별 규칙) 경고 창을 띄우고, 기본 선택은 "아니요"

## 출처

- TextExpander 보안 안내: https://textexpander.com/security , https://textexpander.com/learn/accounts/security/why-snippets-dont-work-in-password-fields
- PhraseExpress 비밀번호 보호: https://www.phraseexpress.com/doc/phrase-files/password/
- Espanso Secure Input: https://espanso.org/docs/troubleshooting/secure-input
- Typinator 개인정보 보호 안내: https://ergonis.com/blog/typinator-privacy-focused-text-expander
- 1Password Secure Snippets: https://www.1password.community/announcements-52/secure-snippets-1password-labs-getting-started-guide-25025 , https://1password.com/blog/1password-labs-features , https://1password.community/discussions/1password/snippets-going-away/167651
- KeePass Auto-Type: https://keepass.info/help/base/autotype.html , https://keepass.info/help/v2/autotype_obfuscation.html
- Windows DPAPI: https://learn.microsoft.com/dotnet/standard/security/how-to-use-data-protection
