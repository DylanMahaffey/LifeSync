// Many people opening the sign-in page while others sign in with a password. Run it with k6 through
// tests/temporary-apps.mjs, as docs/reference/github-checks.md shows. The address is fixed so it can't be pointed at
// a live site.
import http from "k6/http";
import { check, fail } from "k6";

const site = "https://localhost:7011";
const password = "correct horse battery";

export const options = {
  insecureSkipTLSVerify: true, // The local certificate isn't trusted on GitHub's computers.
  scenarios: {
    open_page: { executor: "constant-vus", vus: 20, duration: "30s", exec: "openPage" },
    // Checking a password is slow on purpose, so these are the expensive requests.
    sign_in: { executor: "constant-vus", vus: 5, duration: "30s", exec: "signIn" },
  },
  thresholds: {
    // Separate, because sign-ins are too few to show up in the total.
    "checks{scenario:open_page}": ["rate>0.99"],
    "checks{scenario:sign_in}": ["rate>0.99"],
    // In milliseconds. Generous, because GitHub's shared computers are slower than most and vary.
    "http_req_duration{name:open page}": ["p(95)<200"],
    "http_req_duration{name:send password}": ["p(95)<1500"],
  },
};

function submit(path, fields, name) {
  const page = http.get(`${site}${path}`, { tags: { name: "open form" } });
  return page.submitForm({ fields, params: { redirects: 0, tags: { name } } });
}

export function setup() {
  const email = `load-${Date.now()}@example.test`;
  const response = submit("/account/register", { DisplayName: "Load test", Email: email, Password: password }, "register");
  if (response.status !== 302) fail(`Could not create the test account: ${response.status}`);
  return { email };
}

export function openPage() {
  const response = http.get(`${site}/account/login`, { tags: { name: "open page" } });
  check(response, { "the sign-in page opens": (r) => r.status === 200 });
}

export function signIn({ email }) {
  const response = submit("/account/login", { Email: email, Password: password }, "send password");
  check(response, { "the password is accepted": (r) => r.status === 302 && "__Host-login" in r.cookies });
}
