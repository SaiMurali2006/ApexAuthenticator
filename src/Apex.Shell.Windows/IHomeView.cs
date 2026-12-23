namespace Apex.Shell;

// The app's own main view, shown while the vault is unlocked.
public interface IHomeView
{
    // False while the view can't be seen: stop timers and keep nothing secret on screen.
    void SetActive(bool visible);

    // Escape was pressed. True when the view had something of its own to close, such as a search.
    bool GoBack();
}
