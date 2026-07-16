# User Avatars

B4U displays avatars for Perforce users when identity information is available.

- If the user's Perforce email has a Gravatar, B4U uses that image.
- Otherwise B4U generates an initials avatar with a consistent color derived from the username.
- Avatar results are cached for the session to avoid repeated network requests.
- The current user's avatar appears in the header while connected; user-oriented tools may show the same identity treatment.

A missing external avatar never leaves an empty image: generated initials are always available as the fallback.
