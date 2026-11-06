using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;

namespace Starward.Setup.Core.Github;

public static class GithubApiResponse
{
    public static void EnsureSuccessStatusCode(HttpResponseMessage response)
    {
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests
            && response.Headers.TryGetValues("X-RateLimit-Remaining", out var remaining)
            && remaining.Contains("0"))
        {
            string message = $"GitHub API 请求额度已耗尽（HTTP {(int)response.StatusCode}）。";
            if (response.Headers.TryGetValues("X-RateLimit-Reset", out var reset)
                && long.TryParse(reset.First(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long seconds))
            {
                var retryAt = DateTimeOffset.FromUnixTimeSeconds(seconds).ToLocalTime();
                message += $"服务端预计恢复时间：{retryAt:yyyy-MM-dd HH:mm:ss zzz}（本地时间），届时请手动重试。";
            }
            else
            {
                message += "请稍后手动重试。";
            }
            throw new HttpRequestException(message, null, response.StatusCode);
        }
        response.EnsureSuccessStatusCode();
    }
}
