// "npm run mock": starts the fake API (mock/mock-api.mjs) and the website pointed at it.
// Open http://localhost:5173 and log in with one of the accounts listed at the top of mock-api.mjs.
// Ctrl+C stops both.

import { spawn } from "node:child_process";
import { createServer } from "node:http";
import { createHandler, LOGIN_CODE } from "./mock-api.mjs";

const API_PORT = 5299;

createServer(createHandler()).listen(API_PORT, "127.0.0.1", () => {
  console.log(`Mock API on http://127.0.0.1:${API_PORT}`);
  console.log("Accounts: admin/Admin12345  teacher/Teacher123  assistant/Assistant123  student/Student123  expired/Student123  blocked/Student123");
  console.log(`Login code for everyone: ${LOGIN_CODE}`);

  const web = spawn("npx", ["vite", "--port", "5173"], {
    stdio: "inherit",
    shell: true,
    env: { ...process.env, API_URL: `http://127.0.0.1:${API_PORT}` },
  });
  web.on("exit", (code) => process.exit(code ?? 0));
});
