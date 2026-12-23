# 1. Build the back end in C# and .NET

**Status:** in use since 22 December 2026

## Why

C# and Java were both familiar, and either would work. The login server decided it. ASP.NET Core
Identity already includes password hashing, lockout, email confirmation, password reset and two-step sign-in. With
Spring Security, more of that would be ours to write, and account code is a bad place to write more than necessary.

.NET 10 is a long-term support release, and its Identity also supports passkeys, which are a likely next step.

## Other options

- **Java and Spring:** very mature, especially for microservices. It would be the better choice for customizing
  Keycloak, which is written in Java.

## What it costs

- Services in other languages can still join, because they only need to understand standard tokens. They couldn't share
  this project's code, lint rules or test helpers.
