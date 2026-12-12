# Security

This project is a **mock**: by design, anyone who can reach it can sign in as any test person. That is not a vulnerability. Do not configure any production system to trust its issuer.

Real problems are welcome, for example:

- the mock redirecting to a URI that does not match the client's registered URIs (an open redirect). The built-in `open-dev` client accepts any HTTPS host by design, but only on the paths `/signin-oidc` and `/signout-callback-oidc`: a redirect with that client to any other path, scheme or URI form is a problem;
- markup or script from a test person or a request parameter running in its pages;
- a way to read the signing key.

Report them privately through GitHub: **Security → Report a vulnerability** on this repository. Please do not open a public issue for them.
