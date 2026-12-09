# Proposal

## Why

An agent could not open a review, and the tool gave no reason: "An error occurred invoking 'open_review'." A session
that ends without closing its review leaves a file that names its process. Windows later gave that process number to
a system program that the engineer's account may not ask about. The check for a running session then failed, and the
tool hid the cause. The engineer had to open the review from the command line, and the agent could not read the
comments.

## What Changes

- A leftover session or claim file that names a process of another program no longer stops a tool from opening,
  also when the system does not let the tool ask about that process.
- A tool call that fails for a reason the tool did not expect tells the agent the reason, in ExoCode, ExoRelease and
  ExoInvestigate.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exocode-agent-review-tools`: a leftover session file of another program; a failed call says why.
- `exo-session`: a leftover claim file of another program; a failed call says why.

## Impact

The session check shared by the three tools, and the error handling of their agent tools. No stored data changes.
