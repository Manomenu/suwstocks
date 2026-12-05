import { app } from "@maniumek/suwgate/eslint";
import { defineConfig } from "eslint/config";
import reactHooks from "eslint-plugin-react-hooks";

const UI_TEXT = "Every text the owner reads comes from the dictionary in src/text/text.ts: put the words there and render text.<key>.";

export default defineConfig(
    app({
        root: import.meta.dirname,
        projects: ["./tsconfig.json", "./tsconfig.node.json"],
        ignores: ["src/api/openapi.d.ts"],
        untyped: ["prettier.config.js"],
        features: ["companies"],
        shared: ["api", "text"],
        sharedImports: [["text", "api"]],
    }),
    reactHooks.configs.flat["recommended-latest"],
    {
        files: ["src/**/*.tsx"],
        rules: {
            "no-restricted-syntax": [
                "error",
                { selector: "JSXText[value=/\\p{L}/u]", message: UI_TEXT },
                { selector: "JSXExpressionContainer > Literal[value=/\\p{L}/u]", message: UI_TEXT },
                { selector: "JSXExpressionContainer > TemplateLiteral", message: UI_TEXT },
                {
                    selector: "JSXAttribute[name.name=/^(label|title|hint|placeholder|alt|aria-label|aria-description)$/] > Literal",
                    message: UI_TEXT,
                },
            ],
        },
    },
);
