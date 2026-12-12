# Security

This project is a **mock**: by design, anyone who can reach it can sign in as any test person. That is not a vulnerability. Do not configure any production system to trust its issuer.

Real problems are welcome, for example:

- the mock redirecting to a URI that is not registered for the client (an open redirect);
- markup or script from a test person or a request parameter running in its pages;
- a way to read the signing key.

Report them privately through GitHub: **Security → Report a vulnerability** on this repository. Please do not open a public issue for them.
