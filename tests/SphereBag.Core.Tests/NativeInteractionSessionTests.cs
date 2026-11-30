using SphereBag.Core;

internal static class NativeInteractionSessionTests
{
    public static void RunAll()
    {
        MenuToConfirmation();
        MissingMenuTimesOut();
        UseWithoutMenuCompletes();
        LogoutAndFailureEnd();
        QueuedRequestRenewsDeadline();
        UnrelatedAddonsDoNotStartHandoff();
    }

    private static void MenuToConfirmation()
    {
        var session = new NativeInteractionSession();
        session.Begin(1000, expectingMenu: true);
        Check(session.IsActive, "A queued request must suppress the overlay immediately.");
        Check(!session.Update(1050, true, false) && session.IsActive, "The menu must have time to open.");
        session.Update(1100, true, true);
        session.Update(1116, true, false);
        Check(session.IsActive, "A one-frame gap before a submenu must not restore the overlay.");
        session.Update(1132, true, true);
        session.Update(1148, true, false);
        session.Update(1164, true, true);
        session.Update(10000, true, true);
        Check(session.IsActive, "A visible native confirmation must remain accessible, even beyond the initial timeout.");
        session.Update(10249, true, false);
        Check(session.IsActive, "A closing dialog needs the full quiet grace period.");
        Check(!session.Update(10250, true, false) && !session.IsActive, "The overlay must resume after 250 ms of quiet, without a timeout error.");
    }

    private static void MissingMenuTimesOut()
    {
        var session = new NativeInteractionSession();
        session.Begin(0, expectingMenu: true);
        Check(!session.Update(1499, true, false) && session.IsActive, "A pending menu must retain its opening grace period.");
        Check(session.Update(1500, true, false) && !session.IsActive, "An absent menu must release the overlay and report its timeout.");
        Check(!session.Update(1501, true, false), "Timeout must be reported once, not on every frame.");
    }

    private static void UseWithoutMenuCompletes()
    {
        var session = new NativeInteractionSession();
        session.Begin(500, expectingMenu: false);
        Check(!session.Update(1199, true, false) && session.IsActive, "Use must allow a resulting native dialog time to appear.");
        Check(!session.Update(1200, true, false) && !session.IsActive, "Use without a dialog must resume normally after 700 ms.");
    }

    private static void LogoutAndFailureEnd()
    {
        var session = new NativeInteractionSession();
        session.Begin(0, expectingMenu: true);
        session.Update(10, true, true);
        Check(!session.Update(20, false, true) && !session.IsActive, "Logout must release suppression despite a stale visible addon.");
        session.Begin(30, expectingMenu: true);
        session.End();
        Check(!session.IsActive, "Validation failure or disposal must end suppression immediately.");
        session.End();
        Check(!session.Update(40, true, true) && !session.IsActive, "Ending a session must be idempotent and ignore subsequent addons.");
    }

    private static void QueuedRequestRenewsDeadline()
    {
        var session = new NativeInteractionSession();
        session.Begin(0, expectingMenu: true);
        session.Begin(1400, expectingMenu: true);
        Check(!session.Update(1500, true, false) && session.IsActive, "A queued native call must receive a fresh opening timeout when it executes.");
        Check(!session.Update(2899, true, false) && session.IsActive, "The renewed deadline must not expire early.");
        Check(session.Update(2900, true, false) && !session.IsActive, "A renewed request must still terminate if no menu appears.");
        session.Begin(4000, expectingMenu: false);
        Check(!session.Update(4700, true, false) && !session.IsActive, "A later use request must not inherit the previous menu expectation.");
    }

    private static void UnrelatedAddonsDoNotStartHandoff()
    {
        var session = new NativeInteractionSession();
        Check(!session.Update(0, true, true) && !session.IsActive, "Unrelated game menus must never activate suppression by themselves.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
