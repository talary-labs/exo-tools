---
name: openspec-authoring-guidance
description: "Use when authoring or reviewing any OpenSpec artifact (proposal.md, design.md, spec deltas, tasks.md) for an OpenSpec change, including via /opsx:propose, /opsx:new, /opsx:continue, /opsx:ff, or the openspec CLI. Judgment the OpenSpec skills do not encode: keeping each artifact at its own altitude, the why/what/how split, GIVEN/WHEN/THEN spec scenarios, plain direct language, and no em-dashes."
metadata:
  type: reference
---

# OpenSpec Authoring Guidance

Apply this judgment alongside the OpenSpec skills (openspec-propose, openspec-new-change, openspec-continue-change, openspec-ff-change, and the rest). The OpenSpec skills tell you the mechanics: which command to run, which artifact comes next, the template to fill. They do not encode the judgment below. This skill does.

## Core principle

Keep each artifact at its own altitude and follow the why / what / how split. Design churn in one artifact should never force a rewrite of another, because each artifact only ever holds what belongs at its altitude.

## The artifacts, each at its altitude

**Proposal = the why and the what, at the business-ask altitude.** State the problem, the ask, and the observable outcome for the customer or the business. It must contain no design: no event or type names, no aggregate, handler, or flow mechanics, no "how". If a sentence explains a mechanism, it belongs in design.md. Keeping design out of the proposal means later design churn never forces a proposal rewrite.

**Spec deltas = what the system must guarantee,** written as requirements and behavioural GIVEN/WHEN/THEN scenarios (BDD style: GIVEN the precondition or standing context, WHEN the trigger, THEN the outcome). Pull the standing context out into a GIVEN rather than cramming it into a long WHEN; it reads better and engineers expect the shape from BDD. Use GIVEN only where there is a real precondition, do not force a filler one. Describe behaviour, events, and flows, not method or class names. Code is the source of truth for implementation detail, so naming internal members in a spec only creates drift.

**Design = the how.** The technical decisions, the concrete events and flows chosen, the trade-offs, and the reasoning. Mechanism and alternatives live here, not in the proposal.

**Tasks = the concrete work,** grouped, each item independently verifiable.

## Language, in every artifact

Plain, direct, hit-them-over-the-head English. Name the concrete event, flow, or behaviour rather than reaching for a vague nominalisation ("announce", "handle", "orchestrate", "manage"); say what actually happens. Prefer a little concrete detail over clever concision, and be descriptive enough to be unambiguous at the artifact's altitude, no more.

**No em-dashes** in any OpenSpec prose. This also holds for design docs and TDDs. Use separate sentences, commas, colons, or parentheses instead. This is a hard preference.

## Expect iteration

Expect the wording to take a few iterations. Treat these artifacts as prose to refine together, not a form to fill in once.

## Quick reference

| Artifact | Altitude | Holds | Never holds |
|----------|----------|-------|-------------|
| proposal.md | Business ask | Problem, the ask, observable outcome | Event/type names, aggregate/handler/flow mechanics, any "how" |
| spec deltas | System guarantee | Requirements, GIVEN/WHEN/THEN behaviour | Method/class/internal member names |
| design.md | The how | Technical decisions, concrete events and flows, trade-offs, reasoning, alternatives | (this is where mechanism belongs) |
| tasks.md | Concrete work | Grouped, independently verifiable items | Design rationale (that is design.md) |

## Common mistakes

- **Mechanism in the proposal.** An event name, an endpoint route, "publishes to Service Bus", "the handler rejects" all belong in design.md. If a proposal sentence explains how, move it.
- **Standing context crammed into a long WHEN.** Split it: the precondition becomes a GIVEN, the trigger stays in WHEN.
- **A forced filler GIVEN.** If there is no real precondition, start at WHEN. Do not invent one.
- **Naming internal members in a spec.** Command, handler, aggregate, projection, and DTO names create drift because code is the source of truth. Describe the behaviour instead.
- **Vague nominalisations.** "Manage the link", "handle expiry", "orchestrate the resend" say nothing. Name what happens: "issue a new link and invalidate the previous one".
- **Em-dashes.** Rewrite as separate sentences, commas, colons, or parentheses.
