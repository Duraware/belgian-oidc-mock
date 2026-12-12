# Security

This project is a **mock**: by design, anyone who can reach it can sign in as any test person. That is not a vulnerability. Do not configure any production system to trust its issuer.

The optional access gate (`Mock:AccessPassword`) keeps strangers away from a hosted test instance. It does not change this: whoever has the password can still sign in as anyone.

Real problems are welcome, for example:

- the mock redirecting to a URI that is not registered for the client (an open redirect);
- markup or script from a test person or a request parameter running in its pages;
- a way to read the signing key;
- a way past the access gate without the password, or a way to make it redirect off the site.

Report them privately through GitHub: **Security → Report a vulnerability** on this repository. Please do not open a public issue for them.
