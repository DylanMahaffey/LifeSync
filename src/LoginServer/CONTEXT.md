# Login server: accounts, profiles and signing in for every app

Built with ASP.NET Core Identity and OpenIddict. Only this server reads the login database.

| To change | Go to |
|---|---|
| Signing up, signing in, codes, profiles | [Pages/Account](Pages/Account), with shared account logic in [Accounts](Accounts) |
| What a username may be | [Usernames.cs](Accounts/Usernames.cs) |
| Password checks outside the login page | [AccountSecurity.cs](Accounts/AccountSecurity.cs) |
| The time someone signed in, as apps see it | [LoginSignInManager.cs](Accounts/LoginSignInManager.cs) |
| Getting back to the app someone came from | [SourceApp.cs](Accounts/SourceApp.cs) |
| Emails | The words in [AccountEmails.cs](Accounts/AccountEmails.cs), the sending in [Email](Email) |
| How apps sign people in, and what tokens contain | [OpenId](OpenId), after reading [decision 5](../../docs/decisions/0005-short-lived-tokens.md) |
| Server settings, rate limits, security headers | [Hosting](Hosting), put together in [Program.cs](Program.cs) |
| What is stored about a person | [Data](Data), then [add a migration](../../docs/reference/database.md) |

**Tests:** [tests/LoginServer.Tests](../../tests/LoginServer.Tests), and `SignInTests.cs` in the browser tests.

## Easy to get wrong

- A change here can affect every app, so it needs every test (rule 3).
- Emails are printed in this server's terminal during development, never sent.
