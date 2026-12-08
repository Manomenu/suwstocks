import { resolve } from "node:path";
import { defineConfig } from "@playwright/test";
import { e2eTests } from "@maniumek/suwgate/playwright";

const SERVER_PORT = Number(process.env["E2E_SERVER_PORT"] ?? 6371);
const WEB_PORT = Number(process.env["E2E_WEB_PORT"] ?? 3371);
const TWIN_PORT = Number(process.env["E2E_TWIN_PORT"] ?? SERVER_PORT + 10000);
const DATABASE = process.env["E2E_DATABASE"] ?? "suwstocks_e2e";
const TWIN = `http://127.0.0.1:${TWIN_PORT}`;
const TWIN_KEY = "e2e-twin-key";
const MODEL = "deepseek/deepseek-v4-flash";
const WORK_LOG = resolve(import.meta.dirname, "../../.artifacts/e2e/work-log");

process.env["E2E_TWIN_URL"] = TWIN;

export default defineConfig(
    e2eTests({
        outputDir: "../../.artifacts/e2e/test-results",
        fullyParallel: true,
        workers: 2,
        use: { baseURL: `http://127.0.0.1:${WEB_PORT}` },
        webServer: [
            {
                command: "dotnet run --project Suwstocks.Twins --no-build --no-launch-profile > .artifacts/logs/e2e-twin.log 2>&1",
                cwd: "../..",
                url: `${TWIN}/openrouter/twin/requests`,
                env: { Twin__Url: TWIN, OpenRouter__ApiKey: TWIN_KEY, OpenRouter__Models__0: MODEL },
                reuseExistingServer: false,
                timeout: 60_000,
            },
            {
                command: `rm -rf "${WORK_LOG}" && dotnet run --project Suwstocks.Server --no-build --no-launch-profile > .artifacts/logs/e2e-server.jsonl 2>&1`,
                cwd: "../..",
                url: `http://127.0.0.1:${SERVER_PORT}/api/health`,
                env: {
                    ASPNETCORE_URLS: `http://127.0.0.1:${SERVER_PORT}`,
                    ConnectionStrings__Default:
                        process.env["E2E_CONNECTION_STRING"] ??
                        `Host=127.0.0.1;Port=5603;Database=${DATABASE};Username=suwstocks;Password=suwstocks`,
                    OpenRouter__BaseUrl: `${TWIN}/openrouter/api/v1/`,
                    OpenRouter__ApiKey: TWIN_KEY,
                    OpenRouter__Model: MODEL,
                    Sec__BaseUrl: `${TWIN}/sec/www/`,
                    Sec__DataUrl: `${TWIN}/sec/data/`,
                    Sec__UserAgent: "Suwstocks browser tests",
                    Tiingo__BaseUrl: `${TWIN}/tiingo/`,
                    Tiingo__ApiKey: TWIN_KEY,
                    Finnhub__BaseUrl: `${TWIN}/finnhub/api/v1/`,
                    Finnhub__ApiKey: TWIN_KEY,
                    Logos__BaseUrl: `${TWIN}/logos/`,
                    Debug__Enabled: "true",
                    WorkLog__Folder: WORK_LOG,
                },
                reuseExistingServer: false,
                timeout: 60_000,
            },
            {
                command: `pnpm exec vite --host 127.0.0.1 --port ${WEB_PORT} --strictPort`,
                cwd: "..",
                url: `http://127.0.0.1:${WEB_PORT}`,
                env: { API_PROXY_TARGET: `http://127.0.0.1:${SERVER_PORT}` },
                reuseExistingServer: false,
                timeout: 60_000,
            },
        ],
    }),
);
