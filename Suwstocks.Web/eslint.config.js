import { app } from "@maniumek/suwgate/eslint";
import { defineConfig } from "eslint/config";
import jsxA11y from "eslint-plugin-jsx-a11y";
import reactHooks from "eslint-plugin-react-hooks";

const UI_TEXT = "Every text the owner reads comes from the dictionary in src/text/text.ts: put the words there and render text.<key>.";
const BUTTON_TEXT =
    "A button's label comes from text.buttons in src/text/text.ts, whose test checks that every label starts with a verb: put the label there.";
const BUTTON_LABEL = "JSXElement[openingElement.name.name='Button'] > JSXExpressionContainer";
const NOT_A_BUTTON_WORD = "MemberExpression:not([object.property.name='buttons'])";

export default defineConfig(
    app({
        root: import.meta.dirname,
        projects: ["./tsconfig.json", "./tsconfig.node.json"],
        ignores: ["src/api/openapi.d.ts"],
        untyped: ["prettier.config.js"],
        features: ["companies", "reading"],
        shared: ["api", "text", "screen"],
        sharedImports: [
            ["text", "api"],
            ["screen", "text"],
            ["screen", "api"],
        ],
    }),
    reactHooks.configs.flat["recommended-latest"],
    {
        files: ["src/**/*.tsx"],
        ...jsxA11y.flatConfigs.recommended,
        rules: { ...jsxA11y.flatConfigs.recommended.rules, "jsx-a11y/prefer-tag-over-role": "error" },
    },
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
                { selector: `${BUTTON_LABEL} > ${NOT_A_BUTTON_WORD}`, message: BUTTON_TEXT },
                { selector: `${BUTTON_LABEL} > ConditionalExpression > ${NOT_A_BUTTON_WORD}`, message: BUTTON_TEXT },
            ],
        },
    },
);
