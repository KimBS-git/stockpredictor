# 📈 주가 예측 프로그램

WinForm으로 만든 미국 주식 예측 프로그램입니다.

## 기능

- 미국 주식 종목 검색 (티커 입력)
- 1년치 주가 차트 및 이동평균선(MA5/MA20/MA60) 표시
- 5일/30일/6개월 후 주가 예측 (이동평균 기반)
- 변동성 기반 신뢰구간 자동 계산
- 골든크로스/데드크로스 자동 감지

## 사용 기술

- C# / WinForms (.NET Framework 4.x)
- Yahoo Finance API
- Newtonsoft.Json
- System.Windows.Forms.DataVisualization

## 사용 방법

1. Visual Studio Community에서 솔루션 열기
2. NuGet 패키지 복원
3. F5로 실행
4. 미국 주식 티커 입력 (예: AAPL, TSLA, MSFT)
5. 검색 → 예측하기 버튼 클릭

## 주의사항

⚠️ 이 프로그램은 학습용 시뮬레이션입니다.
실제 투자 판단에 사용하지 마세요.