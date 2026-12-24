using System.Collections.Frozen;

namespace LoginServer.Accounts;

/// <summary>What a username may be. It is part of web addresses in every app, so it can't be a word that they use.</summary>
public static class Usernames
{
    public const int Shortest = 3;
    public const int Longest = 30;
    public const string Pattern = "[A-Za-z0-9]+(-[A-Za-z0-9]+)*";

    private static readonly FrozenSet<string> Reserved = FrozenSet.Create(
        "about", "account", "admin", "administrator", "api", "assets", "calendar", "delete", "edit", "help", "lifesync",
        "login", "logout", "new", "null", "privacy", "profile", "public", "recipe", "recipes", "register", "root",
        "search", "security", "settings", "sign-in", "sign-out", "sign-up", "support", "system", "terms", "undefined",
        "user", "username", "users", "workout", "workouts");

    /// <summary>Usernames are stored in lowercase, so that two can't differ only in their capitals.</summary>
    public static string Normalize(string username) => username.ToLowerInvariant();

    public static bool IsReserved(string normalized) => Reserved.Contains(normalized);
}
