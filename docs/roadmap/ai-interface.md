# AI interface

Lets people use the apps through their own AI. For example, someone asks their AI to read a recipe from a video and add
it to the recipe app. LifeSync itself contains no AI.

- Each app has its own interface to its own data, with the same rules as its pages
- People connect their AI by signing in through the login server
- It needs a public address before an AI that runs elsewhere can reach it, so that part waits until the apps are
  deployed. The rest is built and tested before that.
