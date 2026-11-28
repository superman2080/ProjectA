using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;

namespace ShotStudio
{
    /// <summary>
    /// 로컬 Stable Diffusion WebUI(reForge) 연결. 요청은 이 PC(127.0.0.1)로만 간다.
    /// 설치 경로는 PC마다 달라 프로젝트가 아니라 <c>EditorPrefs</c>에 둔다.
    /// </summary>
    public static class ShotWebUiClient
    {
        public const string DefaultInstallDir = @"C:\Program Files\Stable Diffusion\stable-diffusion-webui-reForge";
        private const string PrefInstallDir = "ShotStudio.WebUiInstallDir";
        private const string PrefUrl = "ShotStudio.WebUiUrl";

        private static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };

        public static string InstallDir
        {
            get => EditorPrefs.GetString(PrefInstallDir, DefaultInstallDir);
            set => EditorPrefs.SetString(PrefInstallDir, value);
        }

        public static string BaseUrl
        {
            get => EditorPrefs.GetString(PrefUrl, "http://127.0.0.1:7860");
            set => EditorPrefs.SetString(PrefUrl, value);
        }

        /// <summary>마지막 점검에서 찾은 ControlNet 모델 전체 이름(해시 포함).</summary>
        public static string CannyModel { get; private set; }
        public static string DepthModel { get; private set; }
        public static string Status { get; private set; } = "확인 전";
        public static bool Ready { get; private set; }

        public static async Task<bool> IsUpAsync()
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                var res = await http.GetAsync(BaseUrl + "/sdapi/v1/sd-models", cts.Token);
                return res.IsSuccessStatusCode;
            }
            catch { return false; }
        }

        /// <summary>
        /// 켜져 있지 않으면 API 모드로 실행하고 준비될 때까지 기다린 뒤, ADetailer · ControlNet 모델을 점검한다.
        /// 문제가 없으면 null, 있으면 사람이 읽을 이유.
        /// </summary>
        public static async Task<string> EnsureReadyAsync(ShotStyleProfile profile, Action<string> report, CancellationToken ct)
        {
            Ready = false;
            if (!await IsUpAsync())
            {
                string err = Launch();
                if (err != null) return Fail(err);
                report?.Invoke("WebUI 실행 중… (처음엔 1~2분)");
                var deadline = DateTime.Now.AddMinutes(8); // 실측 약 3분, 메모리가 빠듯하면 체크포인트(7GB) 로딩이 더 걸린다
                while (!await IsUpAsync())
                {
                    ct.ThrowIfCancellationRequested();
                    if (DateTime.Now > deadline) return Fail("WebUI가 8분 안에 응답하지 않았다 — 최소화된 WebUI 창의 오류 · 메모리 부족을 확인");
                    await Task.Delay(3000, ct);
                }
            }

            // ⚠ 막 켜진 WebUI는 /sd-models가 먼저 열리고 확장 라우트(/controlnet/…)가 몇 초 늦게 붙는다 — 점검을 재시도한다(QA BUG-1).
            report?.Invoke("WebUI 점검 중…");
            var checkDeadline = DateTime.Now.AddSeconds(90);
            string last;
            while ((last = await CheckAsync(profile)) != null)
            {
                ct.ThrowIfCancellationRequested();
                if (DateTime.Now > checkDeadline) return Fail(last);
                await Task.Delay(3000, ct);
            }

            Ready = true;
            Status = "연결됨";
            return null;

            string Fail(string why) { Status = why; return why; }
        }

        /// <summary>ADetailer · ControlNet 모델 점검 한 번. 문제가 없으면 null.</summary>
        private static async Task<string> CheckAsync(ShotStyleProfile profile)
        {
            try
            {
                var scripts = JObject.Parse(await http.GetStringAsync(BaseUrl + "/sdapi/v1/scripts"));
                bool adetailer = scripts["txt2img"]?.ToString().IndexOf("adetailer", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!adetailer) return "ADetailer 확장이 로드되지 않았다(얼굴 다시 그리기에 필요)";

                var models = (JArray)JObject.Parse(await http.GetStringAsync(BaseUrl + "/controlnet/model_list"))["model_list"];
                CannyModel = FindModel(models, profile.cannyModelPrefix);
                DepthModel = FindModel(models, profile.depthModelPrefix);
                if (CannyModel == null) return $"ControlNet 모델 '{profile.cannyModelPrefix}…'이 없다";
                if (DepthModel == null) return $"ControlNet 모델 '{profile.depthModelPrefix}…'이 없다";
                return null;
            }
            catch (Exception e) { return "점검 실패: " + e.Message; }
        }

        private static string FindModel(JArray models, string prefix)
        {
            if (models == null) return null;
            foreach (var m in models)
            {
                string s = m.ToString();
                if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return s;
            }
            return null;
        }

        private static string Launch()
        {
            string dir = InstallDir;
            string python = Path.Combine(dir, "venv", "Scripts", "python.exe");
            if (!File.Exists(python)) return $"WebUI를 찾을 수 없다: {python} — 창의 [WebUI 경로]에서 설치 폴더를 지정";
            try
            {
                Process.Start(new ProcessStartInfo(python, "launch.py --no-half-vae --api --skip-install")
                {
                    WorkingDirectory = dir,
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Minimized,
                });
                Status = "실행 중";
                return null;
            }
            catch (Exception e) { return "WebUI 실행 실패: " + e.Message; }
        }

        public static async Task<JObject> PostAsync(string endpoint, JObject body, CancellationToken ct)
        {
            var content = new StringContent(body.ToString(Newtonsoft.Json.Formatting.None), Encoding.UTF8, "application/json");
            using var reg = ct.Register(() => { _ = InterruptAsync(); });
            var res = await http.PostAsync(BaseUrl + endpoint, content, ct);
            string text = await res.Content.ReadAsStringAsync();
            if (!res.IsSuccessStatusCode) throw new Exception($"{endpoint} {(int)res.StatusCode}: {Trim(text)}");
            return JObject.Parse(text);
        }

        private static async Task InterruptAsync()
        {
            try { await http.PostAsync(BaseUrl + "/sdapi/v1/interrupt", new StringContent("")); } catch { }
        }

        private static string Trim(string s) => s.Length > 400 ? s.Substring(0, 400) + "…" : s;
    }
}
