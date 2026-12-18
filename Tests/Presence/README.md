# Ryven Discord invite checks

Run `dotnet run --project Tests/Presence` with the .NET 10 SDK. The test program links the production party builder, invite parser and public-server lookup. It uses a fake HTTP handler and synthetic activity data. It does not open Discord or Roblox.

## Two-account release test

Use separate Windows computers, Discord desktop accounts and Roblox accounts. Install the same build on both and enable activity tracking and Rich Presence. Launch Roblox via Ryven once on the guest to register the Discord protocol. Restart Roblox after changing integration options.

1. In Settings → Integrations, enable **Allow activity joining** and **Native Discord invites** on the host. Leave **Ask to Join** off. Join a public server with free seats. Confirm another account sees the host's activity and the correct player count. The host cannot verify their own buttons.
2. From the guest profile view of the host, select Join. Confirm the prompt in Ryven. Compare both Roblox Player logs locally. The place and the instance GUID in the most recent “Joining game” line must match. Do not share raw logs.
3. Send a Discord game invite from the host to the guest. Try with Ryven running, then with Ryven closed. Confirm both joins target the same instance.
4. Enable **Ask to Join** and restart. Confirm the guest sees no direct link. Deny one request, then accept another within 30 seconds. Verify that only approval starts a join. Disconnect or switch servers during another request and verify that it cannot authorize the stale request.
5. Disable **Native Discord invites** and test **Join server** with the guest. Verify the browser opens Roblox in the host's exact instance. Disable **Allow activity joining** and verify the join control disappears.
6. Check a full server, a private server, and a reserved server. No join control should be offered. Verify activity clears after leaving.

Counts refresh after 45 seconds from at most five public server pages. Requests for successive pages are spaced three seconds apart. Failed requests back off to two minutes. When no match is available, the count and native invite are omitted. Direct joining may still show a web link when capacity is unknown. Approval mode never falls back to a direct link. Discord rejects simultaneous custom buttons and join secrets.

Hold the release until the guest-side checks pass. Never put a private access code or a raw game launch payload into the activity.
