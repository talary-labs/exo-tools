# Tasks

## 1. Session check

- [x] 1.1 One shared check for "the process that wrote this file still runs", used by the review session file and the tool claim file
- [x] 1.2 A process the system does not let the tool ask about counts as running only when it is the same program
- [x] 1.3 Unit tests: this process, a reused number, an ended process, a protected system process

## 2. Errors

- [x] 2.1 The agent tools of ExoCode, ExoRelease and ExoInvestigate return the reason of an unexpected failure
- [x] 2.2 Unit test: an unexpected failure in open_review reaches the agent with its reason

## 3. Verify

- [x] 3.1 All four unit test projects pass
- [x] 3.2 open_review on a copy of the failing repo, with a session file that names a protected process, opens the review
