using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using LightVideoDownloader.Models;
using LightVideoDownloader.ViewModels;

namespace LightVideoDownloader.Services;

/// <summary>
/// Holds every download card and runs up to <see cref="AppSettings.MaxConcurrent"/> of them at once.
/// The limit is read each time a slot frees up, so changing it in Settings takes effect immediately.
/// </summary>
public sealed class DownloadQueue(IYtDlpService ytDlp, ISettingsService settings)
{
    private readonly object _gate = new();
    private int _running;

    public ObservableCollection<DownloadItemViewModel> Items { get; } = [];

    public void Enqueue(DownloadItemViewModel item)
    {
        Items.Add(item);
        Pump();
    }

    public void ClearFinished()
    {
        foreach (var done in Items.Where(i => i.IsFinished).ToList())
            Items.Remove(done);
    }

    private void Pump()
    {
        while (true)
        {
            DownloadItemViewModel? next;
            lock (_gate)
            {
                if (_running >= settings.Current.MaxConcurrent) return;
                next = Items.FirstOrDefault(i => i.State == DownloadState.Queued);
                if (next is null) return;
                next.State = DownloadState.Downloading;
                _running++;
            }
            _ = RunAsync(next);
        }
    }

    private async Task RunAsync(DownloadItemViewModel item)
    {
        try
        {
            // Progress<T> captures the UI SynchronizationContext, so updates land on the UI thread.
            var progress = new Progress<DownloadProgress>(item.ApplyProgress);
            var status = new Progress<string>(item.ApplyPhase);
            await ytDlp.DownloadAsync(item.Url, item.Options, progress, status, item.Token);
            item.Percent = 100;
            item.Phase = null;
            item.State = DownloadState.Completed;
        }
        catch (OperationCanceledException)
        {
            item.State = DownloadState.Canceled;
        }
        catch (Exception ex)
        {
            item.ErrorMessage = ex.Message;
            item.State = DownloadState.Failed;
        }
        finally
        {
            lock (_gate) _running--;
            Pump();
        }
    }
}
