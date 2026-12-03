import { highlighter } from "@git-diff-view/file";

type Engine = ReturnType<typeof highlighter.getHighlighterEngine>;
type LanguageFn = Parameters<Engine["register"]>[1];

/** YAML with Go template actions as islands, the way highlight.js colours Handlebars in HTML. */
const helm: LanguageFn = (hljs) => ({
  name: "Helm",
  subLanguage: "yaml",
  contains: [
    hljs.COMMENT(/\{\{-?\s*\/\*/, /\*\/\s*-?\}\}/),
    {
      className: "template-tag",
      begin: /\{\{-?/,
      end: /-?\}\}/,
      keywords: {
        keyword: "if else end range with define template block break continue and or not eq ne lt le gt ge",
        literal: "true false nil",
        built_in:
          "include tpl required default empty coalesce ternary quote squote toYaml toJson fromYaml indent nindent trim " +
          "upper lower title printf print len list dict get set hasKey lookup b64enc b64dec sha256sum",
      },
      contains: [
        hljs.QUOTE_STRING_MODE,
        { className: "string", begin: /`/, end: /`/ },
        { className: "template-variable", begin: /\$\w*/ },
        { className: "template-variable", begin: /\.[A-Za-z_][\w.]*/ },
        hljs.NUMBER_MODE,
      ],
    },
  ],
});

/** Makes `helm` available to the diff highlighter; safe to call more than once. */
export function registerHelm(engine: Engine = highlighter.getHighlighterEngine()): void {
  if (!engine.registered("helm")) engine.register("helm", helm);
}
