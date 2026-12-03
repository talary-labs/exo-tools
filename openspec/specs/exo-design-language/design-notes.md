# exo-design-language: design notes

See `docs/design/exo-design-language.md` for the tokens, the parts and the new-tool checklist.

- The shared preferences cookie is `exo_prefs`; ExoCode's diff layout, sidebar and split choices live in the same
  cookie under their own keys.
- The thread button is hidden until hover or focus inside `.anchorable`, shown always with `@media (hover: none)`, and
  whenever its state is not `none`.
- The "agent replied, not read" dot clears when the engineer opens the thread from its button or opens the
  Conversation tab (kept per browser tab).
