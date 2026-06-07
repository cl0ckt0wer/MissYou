# MissYou Claude Instructions

## gstack (required - global install)

Before doing any AI-assisted work, verify gstack is installed:

```bash
test -d ~/.claude/skills/gstack/bin && echo "GSTACK_OK" || echo "GSTACK_MISSING"
```

If `GSTACK_MISSING`, stop and tell the user:

> gstack is required for all AI-assisted work in this repo.
> Install it:
> ```bash
> git clone --depth 1 https://github.com/garrytan/gstack.git ~/.claude/skills/gstack
> cd ~/.claude/skills/gstack && ./setup --team
> ```
> Then restart your AI coding tool.

Do not skip skills, ignore gstack errors, or work around missing gstack.

After install, skills like `/qa`, `/ship`, `/review`, `/investigate`, and `/browse` are available.
Use `/browse` for web browsing, and use `~/.claude/skills/gstack/...` for gstack file paths.
