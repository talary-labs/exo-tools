# Reopen reads the saved review

## Why

- A session that closed a review keeps its old copy. When the developer opens the review again in that session, the old copy comes back. An explanation the developer dismissed in another session shows again, and replies made in the other session are gone. The next save then writes the old copy over the file, so the other session's work is lost.

## What changes

- A closed review that opens again shows what is saved, with every change other sessions made while it was closed.

## Capabilities

- `local-review-server`: what a session shows when it opens a review it closed before.
