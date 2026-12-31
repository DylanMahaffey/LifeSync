# Accessibility: what every page must meet (rule 14)

Every page of every app meets WCAG 2.2 level AA. The ADA doesn't list technical rules for websites, so this widely used
standard is our measure. For each page, new or changed:

- Everything works with the keyboard alone, in a sensible order, and the focused control is easy to see.
- Screen readers announce each field's name, whether it's required, and its errors, and any message that appears.
- Text and controls have enough contrast, and nothing relies on color alone.
- It works at 320 pixels wide and with text enlarged to 200%.
- It has one main heading and a title that says what it is.

Automatic checks find only some problems, so also go through the changed pages by keyboard during the browser check
(rule 13). Add each new page to [AccessibilityTests.cs](../../tests/EndToEnd.Tests/AccessibilityTests.cs).
