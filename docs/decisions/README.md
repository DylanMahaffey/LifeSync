# Decisions

The big technical choices, why they were made, and what they cost. Read the matching one before changing course.

| | Decision |
|---|---|
| [1](0001-csharp-and-dotnet.md) | Build the back end in C# and .NET |
| [2](0002-one-central-login.md) | Use one central login, through OpenID Connect |
| [3](0003-openiddict-and-identity.md) | Build the login server with OpenIddict and ASP.NET Core Identity |
| [4](0004-postgresql.md) | Store data in PostgreSQL |
| [5](0005-short-lived-tokens.md) | Issue short-lived tokens that hold only the user's ID |
| [6](0006-one-repository.md) | Keep every app in one repository, but run each one separately |
| [7](0007-version-7-ids.md) | Give every item a version 7 UUID |
| [8](0008-readable-addresses.md) | Build web addresses from usernames and titles |
| [9](0009-usda-food-data.md) | Keep a copy of the USDA's food data in the recipe app |
| [10](0010-shared-code.md) | Share the code that every app needs |
| [11](0011-one-package-list.md) | Use one list of npm packages for every React app |
| [12](0012-movement-list.md) | Keep a copy of the Free Exercise DB's names in the workout app |
| [13](0013-calories-and-protein.md) | Calculate calories and protein with published formulas |
| [14](0014-read-google-events.md) | Only read events from Google, and store none of them |

Add a record when a choice would be hard to reverse, or when someone is likely to ask "why not something else?". Copy
the headings from an existing one. Don't rewrite an old record when the choice changes: add a new one, and mark the
old one as replaced by it.
