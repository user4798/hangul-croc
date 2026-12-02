using Velopack;
using Velopack.Sources;

namespace HangulExpander.App.Updates;

internal enum UpdateCheckStatus
{
    NotInstalled,
    UpToDate,
    Downloaded,
    Failed,
}

internal sealed record UpdateCheckResult(UpdateCheckStatus Status, string? Version = null, string? Error = null);

/// <summary>
/// GitHub Releases 기반 자동 업데이트 관리 (Velopack).
/// 설치 파일(Setup.exe)로 설치된 환경에서만 동작하며, 오프라인이거나 오류가 나도 앱 사용을 방해하지 않는다.
/// </summary>
internal sealed class UpdateService
{
    public const string RepoUrl = "https://github.com/user4798/hangul-croc";

    private readonly UpdateManager _manager;
    private UpdateInfo? _pendingUpdate;
    private int _checking;

    public bool IsInstalled => _manager.IsInstalled;
    public string? PendingVersion => _pendingUpdate?.TargetFullRelease.Version.ToString();

    public event Action<string>? UpdateReady;

    public UpdateService()
    {
        var source = new GithubSource(RepoUrl, accessToken: null, prerelease: false);
        _manager = new UpdateManager(source);
    }

    public async Task<UpdateCheckResult> CheckAndDownloadAsync()
    {
        if (!_manager.IsInstalled)
            return new UpdateCheckResult(UpdateCheckStatus.NotInstalled);

        if (_pendingUpdate != null)
            return new UpdateCheckResult(UpdateCheckStatus.Downloaded, PendingVersion);

        if (Interlocked.Exchange(ref _checking, 1) == 1)
            return new UpdateCheckResult(UpdateCheckStatus.UpToDate);

        try
        {
            var info = await _manager.CheckForUpdatesAsync().ConfigureAwait(false);
            if (info == null)
                return new UpdateCheckResult(UpdateCheckStatus.UpToDate);

            await _manager.DownloadUpdatesAsync(info).ConfigureAwait(false);
            _pendingUpdate = info;
            string ver = info.TargetFullRelease.Version.ToString();
            UpdateReady?.Invoke(ver);
            return new UpdateCheckResult(UpdateCheckStatus.Downloaded, ver);
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: ex.Message);
        }
        finally
        {
            Interlocked.Exchange(ref _checking, 0);
        }
    }

    /// <summary>다운로드한 새 버전을 적용하고 앱을 다시 시작한다.</summary>
    public void ApplyAndRestart()
    {
        if (_pendingUpdate == null) return;
        _manager.ApplyUpdatesAndRestart(_pendingUpdate.TargetFullRelease);
    }
}
