using System.Threading;
using System.Windows.Threading;

namespace Tukifold.App.Icons;

/// <summary>Runs work on a short-lived STA thread, which Shell image extraction and WPF imaging both require.</summary>
/// <remarks>
/// A thread per call instead of a long-lived worker: icons are composed only when a folder is created or found without
/// its icon, and an idle worker thread would be resident cost for nothing (RNF-02, RNF-03).
/// </remarks>
internal static class StaThread
{
    /// <remarks>
    /// WPF imaging objects create a Dispatcher for this thread; shut it down so it does not outlive the work.
    /// </remarks>
    public static Task<T> Run<T>(string name, Func<T> work)
    {
        ArgumentNullException.ThrowIfNull(work);

        TaskCompletionSource<T> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread thread = new(() =>
        {
            try
            {
                completion.SetResult(work());
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
            finally
            {
                Dispatcher.FromThread(Thread.CurrentThread)?.InvokeShutdown();
            }
        })
        {
            IsBackground = true,
            Name = name,
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }
}
