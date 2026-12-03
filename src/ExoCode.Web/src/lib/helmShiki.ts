import type { LanguageRegistration } from "shiki/core";
import yaml from "@shikijs/langs/yaml";

const word = (words: string[]) => `\\b(?:${words.join("|")})\\b`;

/** YAML with Go template actions, which Shiki has no grammar for. */
const helm: LanguageRegistration = {
  name: "helm",
  displayName: "Helm",
  scopeName: "source.helm",
  embeddedLangs: ["yaml"],
  patterns: [{ include: "source.yaml" }],
  // Injected with left priority so an action is found inside any YAML construct, strings included.
  injections: {
    "L:source.helm - meta.embedded.block.helm - comment.block.helm": {
      patterns: [{ include: "#comment" }, { include: "#action" }],
    },
  },
  repository: {
    comment: { begin: "\\{\\{-?\\s*/\\*", end: "\\*/\\s*-?\\}\\}", name: "comment.block.helm" },
    action: {
      begin: "\\{\\{-?",
      end: "-?\\}\\}",
      beginCaptures: { 0: { name: "punctuation.section.embedded.begin.helm" } },
      endCaptures: { 0: { name: "punctuation.section.embedded.end.helm" } },
      contentName: "meta.embedded.block.helm",
      patterns: [
        { match: '"(?:[^"\\\\]|\\\\.)*"', name: "string.quoted.double.helm" },
        { match: "`[^`]*`", name: "string.quoted.raw.helm" },
        { match: word(["if", "else", "end", "range", "with", "define", "template", "block", "break", "continue"]), name: "keyword.control.helm" },
        { match: word(["and", "or", "not", "eq", "ne", "lt", "le", "gt", "ge"]), name: "keyword.operator.helm" },
        { match: word(["true", "false", "nil"]), name: "constant.language.helm" },
        { match: "\\$[A-Za-z0-9_]*", name: "variable.parameter.helm" },
        { match: "(?<![\\w)\\]])\\.[A-Za-z_]\\w*(?:\\.[A-Za-z_]\\w*)*", name: "support.variable.property.helm" },
        { match: "\\b\\d+(?:\\.\\d+)?\\b", name: "constant.numeric.helm" },
        { match: "\\b[A-Za-z_]\\w*\\b", name: "support.function.helm" },
        { match: "\\||:?=", name: "keyword.operator.helm" },
      ],
    },
  },
};

export default [...yaml, helm];
