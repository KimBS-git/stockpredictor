using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using Newtonsoft.Json.Linq;

namespace StockPredictor
{
    public partial class Form1 : Form
    {
        // 받아온 주가 데이터 (날짜, 종가)
        private List<(DateTime Date, double Price)> stockData = new List<(DateTime, double)>();

        // 각 기간별 이동평균 데이터를 저장
        // 인덱스 i의 값은 stockData[i] 시점의 이동평균값
        private List<double> ma5 = new List<double>();
        private List<double> ma20 = new List<double>();
        private List<double> ma60 = new List<double>();

        private static readonly HttpClient httpClient = new HttpClient();

        public Form1()
        {
            InitializeComponent();
            SetupChart();
        }

        // ─────────────────────────────────────────────
        // 1. 차트 초기 설정
        // ─────────────────────────────────────────────
        private void SetupChart()
        {
            chartStock.Series.Clear();
            chartStock.ChartAreas.Clear();
            chartStock.ChartAreas.Add(new ChartArea("MainArea"));

            ChartArea area = chartStock.ChartAreas["MainArea"];
            area.AxisX.LabelStyle.Format = "yyyy-MM-dd";
            area.AxisX.IntervalType = DateTimeIntervalType.Months;
            area.AxisX.Interval = 1;
            area.AxisX.LabelStyle.Angle = -45;
            area.AxisX.IsLabelAutoFit = true;

            // 실제 주가 (파란 실선) - 가장 진하게
            chartStock.Series.Add(new Series("실제 주가")
            {
                ChartType = SeriesChartType.Line,
                BorderWidth = 2,
                Color = System.Drawing.Color.RoyalBlue
            });

            // MA5 (주황 실선) - 단기 추세
            chartStock.Series.Add(new Series("MA5 (단기)")
            {
                ChartType = SeriesChartType.Line,
                BorderWidth = 1,
                Color = System.Drawing.Color.Orange
            });

            // MA20 (분홍 실선) - 중기 추세
            chartStock.Series.Add(new Series("MA20 (중기)")
            {
                ChartType = SeriesChartType.Line,
                BorderWidth = 1,
                Color = System.Drawing.Color.HotPink
            });

            // MA60 (회색 실선) - 장기 추세
            chartStock.Series.Add(new Series("MA60 (장기)")
            {
                ChartType = SeriesChartType.Line,
                BorderWidth = 1,
                Color = System.Drawing.Color.Gray
            });

            // 예측 중심값 (보라 점선)
            chartStock.Series.Add(new Series("예측 (중심)")
            {
                ChartType = SeriesChartType.Line,
                BorderWidth = 2,
                BorderDashStyle = ChartDashStyle.Dash,
                Color = System.Drawing.Color.Purple
            });

            // 예측 상한선
            chartStock.Series.Add(new Series("예측 상한")
            {
                ChartType = SeriesChartType.Line,
                BorderWidth = 1,
                BorderDashStyle = ChartDashStyle.Dot,
                Color = System.Drawing.Color.IndianRed
            });

            // 예측 하한선
            chartStock.Series.Add(new Series("예측 하한")
            {
                ChartType = SeriesChartType.Line,
                BorderWidth = 1,
                BorderDashStyle = ChartDashStyle.Dot,
                Color = System.Drawing.Color.SeaGreen
            });
        }

        // ─────────────────────────────────────────────
        // 2. "검색" 버튼 클릭
        // ─────────────────────────────────────────────
        private async void btnSearch_Click(object sender, EventArgs e)
        {
            string symbol = txtSymbol.Text.Trim().ToUpper();

            if (string.IsNullOrEmpty(symbol))
            {
                MessageBox.Show("종목 티커를 입력해주세요. (예: AAPL, TSLA, MSFT)");
                return;
            }

            btnSearch.Enabled = false;
            btnSearch.Text = "조회 중...";

            try
            {
                stockData = await FetchStockDataAsync(symbol);

                if (stockData.Count == 0)
                {
                    MessageBox.Show("데이터를 가져오지 못했습니다. 티커를 확인해주세요.");
                    return;
                }

                // 이동평균 계산
                CalculateMovingAverages();

                DisplayStockInfo();
                DrawChart();

                // 예측 결과 초기화
                lblPredict5.Text = "-";
                lblPredict30.Text = "-";
                lblPredict180.Text = "-";
                txtResult.Text = "예측하기 버튼을 눌러주세요.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"오류 발생: {ex.Message}\n\n인터넷 연결을 확인하거나 티커가 올바른지 확인해주세요.");
            }
            finally
            {
                btnSearch.Enabled = true;
                btnSearch.Text = "검색";
            }
        }

        // ─────────────────────────────────────────────
        // 3. Yahoo Finance API에서 데이터 가져오기
        // ─────────────────────────────────────────────
        private async Task<List<(DateTime, double)>> FetchStockDataAsync(string symbol)
        {
            List<(DateTime, double)> result = new List<(DateTime, double)>();

            string url = $"https://query1.finance.yahoo.com/v8/finance/chart/{symbol}?interval=1d&range=1y";

            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

            HttpResponseMessage response = await httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();

            string json = await response.Content.ReadAsStringAsync();

            JObject root = JObject.Parse(json);
            JToken resultNode = root["chart"]["result"][0];

            JArray timestamps = (JArray)resultNode["timestamp"];
            JArray closes = (JArray)resultNode["indicators"]["quote"][0]["close"];

            for (int i = 0; i < timestamps.Count; i++)
            {
                if (closes[i].Type == JTokenType.Null) continue;

                long unixTime = (long)timestamps[i];
                DateTime date = DateTimeOffset.FromUnixTimeSeconds(unixTime).LocalDateTime;
                double price = (double)closes[i];

                result.Add((date, price));
            }

            return result;
        }

        // ─────────────────────────────────────────────
        // 4. 이동평균 계산하기 (핵심!)
        // ─────────────────────────────────────────────
        // [개념]
        // N일 이동평균 = 오늘부터 과거 N일간의 종가 평균
        //
        // 예) 5일 이동평균을 구할 때, 10번째 날의 MA5는
        //     6, 7, 8, 9, 10번째 날 종가 5개를 더해서 5로 나눈 값
        //
        // 처음 N-1일은 충분한 과거 데이터가 없어서 계산 불가 → 0으로 둠
        // ─────────────────────────────────────────────
        private void CalculateMovingAverages()
        {
            ma5 = ComputeMA(5);
            ma20 = ComputeMA(20);
            ma60 = ComputeMA(60);
        }

        private List<double> ComputeMA(int period)
        {
            List<double> result = new List<double>();

            for (int i = 0; i < stockData.Count; i++)
            {
                // 과거 데이터가 충분하지 않으면 0 (차트에 안 그려짐)
                if (i < period - 1)
                {
                    result.Add(0);
                    continue;
                }

                // 과거 period일간 종가 합계 / period
                double sum = 0;
                for (int j = i - period + 1; j <= i; j++)
                {
                    sum += stockData[j].Price;
                }
                result.Add(sum / period);
            }

            return result;
        }

        // ─────────────────────────────────────────────
        // 5. 기본 정보 표시
        // ─────────────────────────────────────────────
        private void DisplayStockInfo()
        {
            if (stockData.Count == 0) return;

            double current = stockData.Last().Price;
            double high = stockData.Max(d => d.Price);
            double low = stockData.Min(d => d.Price);

            lblCurrentPrice.Text = $"${current:N2}";
            lblHigh.Text = $"${high:N2}";
            lblLow.Text = $"${low:N2}";
        }

        // ─────────────────────────────────────────────
        // 6. 차트에 그리기
        // ─────────────────────────────────────────────
        private void DrawChart()
        {
            // 모든 시리즈 초기화
            foreach (var s in chartStock.Series)
            {
                s.Points.Clear();
            }

            // 실제 주가
            foreach (var data in stockData)
            {
                chartStock.Series["실제 주가"].Points.AddXY(data.Date, data.Price);
            }

            // 이동평균선들 (0인 값은 안 그림)
            for (int i = 0; i < stockData.Count; i++)
            {
                if (ma5[i] > 0)
                    chartStock.Series["MA5 (단기)"].Points.AddXY(stockData[i].Date, ma5[i]);
                if (ma20[i] > 0)
                    chartStock.Series["MA20 (중기)"].Points.AddXY(stockData[i].Date, ma20[i]);
                if (ma60[i] > 0)
                    chartStock.Series["MA60 (장기)"].Points.AddXY(stockData[i].Date, ma60[i]);
            }
        }

        // ─────────────────────────────────────────────
        // 7. "예측하기" 버튼 클릭
        // ─────────────────────────────────────────────
        private void btnPredict_Click(object sender, EventArgs e)
        {
            if (stockData.Count < 60)
            {
                MessageBox.Show("데이터가 부족합니다. 먼저 종목을 검색해주세요.\n(MA60 계산을 위해 최소 60일치 필요)");
                return;
            }

            // 이동평균 기반 예측
            double predict5 = PredictByMA(ma5, 5);       // 단기는 MA5 기반
            double predict30 = PredictByMA(ma20, 30);    // 중기는 MA20 기반
            double predict180 = PredictByMA(ma60, 180);  // 장기는 MA60 기반

            // 변동성 기반으로 오차 범위 계산
            // 단기는 변동성이 작고, 장기는 변동성이 크게 자동 조정됨
            double volatility = CalculateVolatility();
            double errorRate5 = volatility * Math.Sqrt(5);      // 5일 변동성
            double errorRate30 = volatility * Math.Sqrt(30);    // 30일 변동성
            double errorRate180 = volatility * Math.Sqrt(180);  // 180일 변동성

            // 범위 계산
            (double low5, double high5) = GetRange(predict5, errorRate5);
            (double low30, double high30) = GetRange(predict30, errorRate30);
            (double low180, double high180) = GetRange(predict180, errorRate180);

            // 라벨에 표시 (두 줄로)
            lblPredict5.Text = $"${low5:N2}\r\n~ ${high5:N2}";
            lblPredict30.Text = $"${low30:N2}\r\n~ ${high30:N2}";
            lblPredict180.Text = $"${low180:N2}\r\n~ ${high180:N2}";

            // 차트에 예측선 그리기
            DrawPredictionLines(predict5, predict30, predict180,
                                errorRate5, errorRate30, errorRate180);

            // 차트 분석 신호 감지
            string signal = DetectTrendSignal();

            // 상세 결과
            double currentPrice = stockData.Last().Price;
            double change5 = (predict5 - currentPrice) / currentPrice * 100;
            double change30 = (predict30 - currentPrice) / currentPrice * 100;
            double change180 = (predict180 - currentPrice) / currentPrice * 100;

            txtResult.Text =
                $"━━━ 예측 결과 (이동평균 기반) ━━━\r\n" +
                $"현재가: ${currentPrice:N2}\r\n" +
                $"\r\n" +
                $"[5일 후 - 단기 / MA5 기반]\r\n" +
                $"   범위: ${low5:N2} ~ ${high5:N2} (±{errorRate5 * 100:F1}%)\r\n" +
                $"   중심: ${predict5:N2} ({(change5 >= 0 ? "↑" : "↓")}{Math.Abs(change5):F2}%)\r\n" +
                $"\r\n" +
                $"[30일 후 - 중기 / MA20 기반]\r\n" +
                $"   범위: ${low30:N2} ~ ${high30:N2} (±{errorRate30 * 100:F1}%)\r\n" +
                $"   중심: ${predict30:N2} ({(change30 >= 0 ? "↑" : "↓")}{Math.Abs(change30):F2}%)\r\n" +
                $"\r\n" +
                $"[6개월 후 - 장기 / MA60 기반]\r\n" +
                $"   범위: ${low180:N2} ~ ${high180:N2} (±{errorRate180 * 100:F1}%)\r\n" +
                $"   중심: ${predict180:N2} ({(change180 >= 0 ? "↑" : "↓")}{Math.Abs(change180):F2}%)\r\n" +
                $"\r\n" +
                $"━━━ 차트 분석 신호 ━━━\r\n" +
                signal +
                $"\r\n" +
                $"⚠ 본 예측은 학습용 시뮬레이션입니다.\r\n" +
                $"실제 투자 판단에 사용하지 마세요.";
        }

        // ─────────────────────────────────────────────
        // 8. 이동평균의 기울기로 미래 예측
        // ─────────────────────────────────────────────
        // [원리]
        // 이동평균선의 최근 추세(기울기)를 계산해서 미래로 연장.
        // 예) MA5가 최근 5일간 하루에 평균 $0.5씩 올랐다면,
        //     5일 후에는 현재 MA5 + ($0.5 × 5)만큼 오를 거라고 예측.
        // ─────────────────────────────────────────────
        private double PredictByMA(List<double> ma, int days)
        {
            // 0이 아닌 마지막 유효 값들만 추출 (최근 20개)
            List<double> validMA = new List<double>();
            for (int i = ma.Count - 1; i >= 0 && validMA.Count < 20; i--)
            {
                if (ma[i] > 0)
                    validMA.Insert(0, ma[i]);
            }

            if (validMA.Count < 2) return stockData.Last().Price;

            // 최근 N일간 이동평균의 일 평균 변화량 (기울기)
            int n = validMA.Count;
            double totalChange = validMA[n - 1] - validMA[0];
            double avgChangePerDay = totalChange / (n - 1);

            // 마지막 MA값에서 days일만큼 연장
            double predicted = validMA[n - 1] + avgChangePerDay * days;

            return predicted;
        }

        // ─────────────────────────────────────────────
        // 9. 변동성 계산 (표준편차 기반)
        // ─────────────────────────────────────────────
        // [원리]
        // 주가의 일일 수익률(%) 표준편차 = 변동성
        // 변동성이 크면 미래 예측이 더 불확실 → 오차범위 넓어짐
        // 변동성이 작으면 안정적 → 오차범위 좁아짐
        // ─────────────────────────────────────────────
        private double CalculateVolatility()
        {
            // 일일 수익률(%) 계산
            List<double> dailyReturns = new List<double>();
            for (int i = 1; i < stockData.Count; i++)
            {
                double prev = stockData[i - 1].Price;
                double curr = stockData[i].Price;
                double returnRate = (curr - prev) / prev;  // 수익률
                dailyReturns.Add(returnRate);
            }

            // 평균
            double mean = dailyReturns.Average();

            // 분산 → 표준편차
            double variance = dailyReturns.Sum(r => (r - mean) * (r - mean)) / dailyReturns.Count;
            double stdDev = Math.Sqrt(variance);

            return stdDev;
        }

        // ─────────────────────────────────────────────
        // 10. 오차범위 적용한 범위 구하기
        // ─────────────────────────────────────────────
        private (double Low, double High) GetRange(double center, double errorRate)
        {
            double low = center * (1 - errorRate);
            double high = center * (1 + errorRate);
            return (low, high);
        }

        // ─────────────────────────────────────────────
        // 11. 차트에 예측선 그리기 (가변 오차범위 적용)
        // ─────────────────────────────────────────────
        private void DrawPredictionLines(double p5, double p30, double p180,
                                         double err5, double err30, double err180)
        {
            chartStock.Series["예측 (중심)"].Points.Clear();
            chartStock.Series["예측 상한"].Points.Clear();
            chartStock.Series["예측 하한"].Points.Clear();

            var last = stockData.Last();
            DateTime baseDate = last.Date;
            double basePrice = last.Price;

            // 중심선
            chartStock.Series["예측 (중심)"].Points.AddXY(baseDate, basePrice);
            chartStock.Series["예측 (중심)"].Points.AddXY(baseDate.AddDays(5), p5);
            chartStock.Series["예측 (중심)"].Points.AddXY(baseDate.AddDays(30), p30);
            chartStock.Series["예측 (중심)"].Points.AddXY(baseDate.AddDays(180), p180);

            // 상한선 (오차율만큼 위)
            chartStock.Series["예측 상한"].Points.AddXY(baseDate, basePrice);
            chartStock.Series["예측 상한"].Points.AddXY(baseDate.AddDays(5), p5 * (1 + err5));
            chartStock.Series["예측 상한"].Points.AddXY(baseDate.AddDays(30), p30 * (1 + err30));
            chartStock.Series["예측 상한"].Points.AddXY(baseDate.AddDays(180), p180 * (1 + err180));

            // 하한선 (오차율만큼 아래)
            chartStock.Series["예측 하한"].Points.AddXY(baseDate, basePrice);
            chartStock.Series["예측 하한"].Points.AddXY(baseDate.AddDays(5), p5 * (1 - err5));
            chartStock.Series["예측 하한"].Points.AddXY(baseDate.AddDays(30), p30 * (1 - err30));
            chartStock.Series["예측 하한"].Points.AddXY(baseDate.AddDays(180), p180 * (1 - err180));
        }

        // ─────────────────────────────────────────────
        // 12. 차트 분석 신호 감지 (골든크로스, 데드크로스 등)
        // ─────────────────────────────────────────────
        private string DetectTrendSignal()
        {
            string result = "";
            int last = stockData.Count - 1;

            if (last < 60) return "데이터 부족으로 신호 분석 불가\r\n";

            double currentPrice = stockData[last].Price;
            double lastMA5 = ma5[last];
            double lastMA20 = ma20[last];
            double lastMA60 = ma60[last];

            // 1) 골든크로스 / 데드크로스 (최근 5일 내 발생 확인)
            bool goldenCross = false;
            bool deadCross = false;
            for (int i = last - 5; i <= last; i++)
            {
                if (i < 1 || ma5[i] == 0 || ma20[i] == 0 || ma5[i - 1] == 0 || ma20[i - 1] == 0)
                    continue;

                // 어제는 MA5 < MA20, 오늘은 MA5 > MA20 → 골든크로스
                if (ma5[i - 1] < ma20[i - 1] && ma5[i] > ma20[i])
                    goldenCross = true;
                // 반대면 데드크로스
                if (ma5[i - 1] > ma20[i - 1] && ma5[i] < ma20[i])
                    deadCross = true;
            }

            if (goldenCross)
                result += "🟢 최근 5일 내 골든크로스 발생! (단기 상승 신호)\r\n";
            else if (deadCross)
                result += "🔴 최근 5일 내 데드크로스 발생! (단기 하락 신호)\r\n";

            // 2) 현재가와 이동평균선들의 위치 관계
            if (currentPrice > lastMA5 && lastMA5 > lastMA20 && lastMA20 > lastMA60)
                result += "📈 정배열: 강한 상승 추세 (현재가 > MA5 > MA20 > MA60)\r\n";
            else if (currentPrice < lastMA5 && lastMA5 < lastMA20 && lastMA20 < lastMA60)
                result += "📉 역배열: 강한 하락 추세 (현재가 < MA5 < MA20 < MA60)\r\n";
            else
                result += "↔ 혼조세: 명확한 추세 없음 (이동평균선 교차 상태)\r\n";

            // 3) MA20 기준 위/아래
            double diff20 = (currentPrice - lastMA20) / lastMA20 * 100;
            if (Math.Abs(diff20) > 5)
            {
                string direction = diff20 > 0 ? "위" : "아래";
                result += $"⚡ 현재가가 MA20 대비 {Math.Abs(diff20):F1}% {direction}에 위치 (과열/침체 가능성)\r\n";
            }

            return result;
        }
    }
}