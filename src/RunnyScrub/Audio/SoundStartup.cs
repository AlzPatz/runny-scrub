namespace RunnyScrub.Audio;

/// <summary>
/// Audio device start-up with a silent fallback. If the context can't initialise, one line goes to the log, the
/// session uses a <see cref="SilentSoundBackend"/>, and the per-frame update and shutdown never touch the context.
/// </summary>
public sealed class SoundStartup
{
    public const string UnavailablePrefix = "audio unavailable: ";

    private SoundStartup(ISoundBackend backend, bool contextInitialized)
    {
        Backend = backend;
        ContextInitialized = contextInitialized;
    }

    /// <summary>The backend for the session: the made one, or a silent one if the context failed.</summary>
    public ISoundBackend Backend { get; }

    /// <summary>True when <c>initContext</c> succeeded; only then are the update and shutdown actions run.</summary>
    public bool ContextInitialized { get; }

    /// <summary>
    /// Runs <paramref name="initContext"/>; on success makes the backend with <paramref name="makeBackend"/>, on an
    /// exception writes <c>audio unavailable: &lt;type&gt;: &lt;message&gt;</c> to <paramref name="log"/> and
    /// goes silent without calling <paramref name="makeBackend"/>.
    /// </summary>
    public static SoundStartup Create(Action initContext, Func<ISoundBackend> makeBackend, TextWriter log)
    {
        try
        {
            initContext();
        }
        catch (Exception e)
        {
            log.WriteLine(UnavailablePrefix + e.GetType().Name + ": " + e.Message);
            return new SoundStartup(new SilentSoundBackend(), false);
        }

        return new SoundStartup(makeBackend(), true);
    }

    /// <summary>Runs the per-frame context update, only if the context started.</summary>
    public void Update(Action updateContext)
    {
        if (ContextInitialized)
        {
            updateContext();
        }
    }

    /// <summary>Runs the context shutdown, only if the context started.</summary>
    public void Shutdown(Action deinitContext)
    {
        if (ContextInitialized)
        {
            deinitContext();
        }
    }
}
