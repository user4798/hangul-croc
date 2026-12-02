# 한글 확장 시험판 (HangulSpike)

3단계 시험판입니다. 계획과 결과표는 [docs/03-spike-plan.md](../docs/03-spike-plan.md)에 있습니다.

## 빌드

```
dotnet build spike/HangulSpike -c Release
```

## 실행

```
spike\HangulSpike\bin\Release\net10.0-windows\HangulSpike.exe
```

- 실행하면 항상 위에 떠 있는 작은 창이 열립니다. 창을 닫으면 키보드 감시도 끝납니다.
- 시험 전에 Breevy, Espanso, Typoon을 끄세요. 켜져 있으면 약어가 두 번 바뀝니다.
- 키 입력 내용은 저장하지 않습니다. 로그에는 발동한 약어와 처리 방법만 남습니다.

## 한글 조합 계산 자체 시험

```
spike\HangulSpike\bin\Release\net10.0-windows\HangulSpike.exe --selftest
```
