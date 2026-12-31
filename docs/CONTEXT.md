# Documents: how they are organized

Read this only when changing the documents themselves. They follow the
[Interpretable Context Methodology](https://github.com/RinDig/icm-architect): a small entry page, a page for each area and
each step, and everything else read only when it is needed.

| Folder | What it holds |
|---|---|
| [workflow](workflow) | The steps of every change, in order. Each one says what to read, what to do, and how it is checked |
| [reference](reference) | What stays the same for every change, such as how to change a database |
| [decisions](decisions/README.md) | Why something is as it is |
| [roadmap](roadmap/CONTEXT.md) | What is planned. Its `CONTEXT.md` has what is being built now, the order and the status, and each app or topic has a page |

- Each fact has one home. Other pages link to it. `AGENTS.md` has a short version of each rule, and the page it links to
  has the details. Change both together.
- `AGENTS.md` is read in every session, so it stays at about 60 lines. `CLAUDE.md` only points to it.
- A step with everything it says to read, apart from the diff, stays under about 8,000 tokens, which is roughly 32 KB.

Two things differ from the method on purpose:

- The steps are files and not folders, because what they make is a branch or a pull request and not a file.
- `AGENTS.md` holds the rules as well as the map, so that no rule is missed because its page wasn't opened.
