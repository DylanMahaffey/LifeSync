// Runs every app with a new, empty database, apart from your own copy and its data. Removes everything afterwards.
//
//   node tests/temporary-apps.mjs                 creates an account, and keeps them running until Ctrl+C
//   node tests/temporary-apps.mjs <command...>    runs a command against them, then stops
//
// --for-load-tests, before the command, lifts the sign-in rate limit and confirms new accounts without an email.
//
// Needs Docker, and the trusted local HTTPS certificate from the README.
import { execFileSync, spawn } from "node:child_process";
import { mkdtempSync, readFileSync, rmSync } from "node:fs";
import { request } from "node:https";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { setTimeout as delay } from "node:timers/promises";

const loginUrl = "https://localhost:7011";
const sampleUrl = "https://localhost:7111";
const recipesUrl = "https://localhost:7211";
const workoutsUrl = "https://localhost:7311";
const calendarUrl = "https://localhost:7411";
const clientSecret = "local-development-only";
const account = { DisplayName: "Test Person", Email: "test@example.test", Password: "correct horse battery" };
const root = resolve(import.meta.dirname, "..");
const folder = mkdtempSync(join(tmpdir(), "temporary-apps-"));
const args = process.argv.slice(2);
const forLoadTests = args[0] === "--for-load-tests" && Boolean(args.shift());
const command = args.join(" ");
const confirmNewUsers = `
  CREATE FUNCTION confirm_email() RETURNS trigger LANGUAGE plpgsql AS
    'BEGIN NEW."EmailConfirmed" := true; RETURN NEW; END';
  CREATE TRIGGER confirm_email BEFORE INSERT ON "AspNetUsers" FOR EACH ROW EXECUTE FUNCTION confirm_email();`;
const apps = [];
let certificate;
let database;

const run = (file, ...args) => execFileSync(file, args, { cwd: root, encoding: "utf8" }).trim();

const finished = (child) => new Promise((done) => {
  if (child.exitCode !== null || child.signalCode !== null) done(child.exitCode);
  child.once("exit", done);
});

const send = (url, options, content) => new Promise((done, fail) => {
  request(url, { ca: certificate, ...options }, async (response) => {
    try {
      let text = "";
      for await (const part of response) text += part;
      done({ status: response.statusCode, headers: response.headers, text });
    } catch (error) {
      fail(error);
    }
  }).on("error", fail).end(content);
});

const answers = (url) => send(url).then(({ status }) => status === 200, () => false);

const runSql = (sql) => run("docker", "exec", database, "psql", "--username", "postgres", "--dbname", "login", "--command", sql);

// An account that can sign in right away, so that nobody has to sign up by hand for each check.
async function createAccount() {
  const address = `${loginUrl}/account/register`;
  const { headers, text } = await send(address);
  const token = /name="__RequestVerificationToken"[^>]*value="([^"]+)"/.exec(text)[1];
  const { status } = await send(address, {
    method: "POST",
    headers: {
      "Content-Type": "application/x-www-form-urlencoded",
      Cookie: headers["set-cookie"].map((cookie) => cookie.split(";")[0]).join("; "),
    },
  }, new URLSearchParams({ ...account, __RequestVerificationToken: token }).toString());
  if (status !== 302) throw new Error(`The account was not created: ${status}`);
  runSql(`UPDATE "AspNetUsers" SET "EmailConfirmed" = true, "Handle" = 'tester'`);
}

// The login server's settings for an app that signs people in.
const client = (index, id, url, signInPath) => Object.fromEntries(Object.entries({
  ClientId: id,
  DisplayName: id,
  ClientSecret: clientSecret,
  SignInUrl: `${url}${signInPath}`,
  RedirectUris__0: `${url}/signin-oidc`,
  PostLogoutRedirectUris__0: `${url}/signout-callback-oidc`,
}).map(([name, value]) => [`LoginServer__Clients__${index}__${name}`, value]));

// The matching settings for the app itself.
const signInAs = (id) => ({ Login__Authority: loginUrl, Login__ClientId: id, Login__ClientSecret: clientSecret });

async function start(project, url, healthUrl, settings) {
  const output = join(folder, project);
  run("dotnet", "publish", join(root, project), "--output", output, "--artifacts-path", join(folder, "build"));
  const app = spawn("dotnet", [`${project.split("/").at(-1)}.dll`], {
    cwd: output,
    env: { ...process.env, ASPNETCORE_ENVIRONMENT: "Testing", ASPNETCORE_URLS: url, ...settings },
    stdio: ["ignore", "inherit", "inherit"],
  });
  apps.push(app);
  for (let attempt = 0; attempt < 60 && app.exitCode === null; attempt++) {
    if (await answers(healthUrl)) return;
    await delay(500);
  }
  throw new Error(`${project} did not start.`);
}

async function main() {
  // Node.js doesn't know the local HTTPS certificate, so give it the public part.
  const certificateFile = join(folder, "localhost.pem");
  run("dotnet", "dev-certs", "https", "--export-path", certificateFile, "--format", "PEM");
  certificate = readFileSync(certificateFile);

  // Keep the version the same as compose.yaml. Docker picks a free port.
  database = run("docker", "run", "--detach", "--env", "POSTGRES_PASSWORD=temporary",
    "--publish", "127.0.0.1::5432", "postgres:18", "-c", "fsync=off");
  const port = run("docker", "port", database, "5432").split(":").at(-1);

  const connectTo = (name) => `Host=127.0.0.1;Port=${port};Database=${name};Username=postgres;Password=temporary`;

  await start("src/LoginServer", loginUrl, `${loginUrl}/health`, {
    ConnectionStrings__Login: connectTo("login"),
    LoginServer__PublicUrl: loginUrl,
    ...client(0, "sample-app", sampleUrl, "/me"),
    ...client(1, "recipes", recipesUrl, "/sign-in"),
    ...client(2, "workouts", workoutsUrl, "/sign-in"),
    ...client(3, "calendar", calendarUrl, "/sign-in"),
    LoginServer__Services__0: "workouts-api",
    LoginServer__Clients__3__Services__0: "workouts-api",
    ...(forLoadTests && { LoginServer__AccountPostsPerMinute: "1000000", Logging__LogLevel__Default: "Warning" }),
  });
  if (forLoadTests) {
    runSql(confirmNewUsers);
  }

  await start("samples/SampleApp", sampleUrl, sampleUrl, signInAs("sample-app"));
  await start("src/Recipes", recipesUrl, recipesUrl, {
    ConnectionStrings__Recipes: connectTo("recipes"),
    ...signInAs("recipes"),
  });
  await start("src/Workouts", workoutsUrl, workoutsUrl, {
    ConnectionStrings__Workouts: connectTo("workouts"),
    ...signInAs("workouts"),
  });
  await start("src/Calendar", calendarUrl, calendarUrl, {
    ConnectionStrings__Calendar: connectTo("calendar"),
    Workouts__Url: workoutsUrl,
    Google__ClientId: "", // Google only sends people back to your own copy.
    Google__ClientSecret: "",
    ...signInAs("calendar"),
  });

  if (!command) {
    await createAccount();
    console.log(`\nReady: ${recipesUrl}, ${workoutsUrl}, ${calendarUrl}, ${sampleUrl} and ${loginUrl}.\nSign in as ${account.Email} with the password "${account.Password}". Emails are printed here. Press Ctrl+C to stop.\n`);
    await new Promise((done) => process.once("SIGINT", done));
    return 0;
  }

  return await finished(spawn(command, { cwd: root, shell: true, stdio: "inherit" }));
}

try {
  process.exitCode = await main();
} finally {
  for (const app of apps) {
    app.kill();
    await finished(app);
  }

  if (database) run("docker", "rm", "--force", "--volumes", database);
  rmSync(folder, { recursive: true, force: true, maxRetries: 4, retryDelay: 250 });
}
