# weblatez sample document

This sample renders **Markdown** and **LaTeX math** together. Inline math can be written as `$e^{i\pi}+1=0$`, which renders as $e^{i\pi}+1=0$; `\(...\)` style delimiters work as well: \(a^2+b^2=c^2\).

## Quadratic formula

For the quadratic equation $ax^2+bx+c=0\ (a\neq 0)$, the two roots are:

$$
x = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}
$$

## Multi-line equations

The `\begin{aligned}` environment aligns the equals signs, for example the Gaussian integral and Euler identity:

\begin{aligned}
\int_{-\infty}^{+\infty} e^{-x^2}\,dx &= \sqrt{\pi} \\
e^{i\pi} + 1 &= 0
\end{aligned}

## Matrices and piecewise functions

$$
A = \begin{pmatrix}
a_{11} & a_{12} & a_{13} \\
a_{21} & a_{22} & a_{23} \\
a_{31} & a_{32} & a_{33}
\end{pmatrix},
\qquad
f(x) = \begin{cases}
x^2, & x \ge 0 \\
-x, & x < 0
\end{cases}
$$

## Common Markdown

- Headings, lists, quotes, tables and code blocks all work
- Math supports `$...$`, `$$...$$`, `\(...\)`, `\[...\]` and `\begin{...}` environments
- Content inside code blocks is never parsed as math

> Mathematics is the door and key of the sciences.

| Function | Expression | Domain |
| --- | --- | --- |
| Sine | $\sin x$ | $\mathbb{R}$ |
| Logarithm | $\ln x$ | $x > 0$ |
| Absolute value | $\lvert x \rvert$ | $\mathbb{R}$ |

```latex
% content inside a code block is left as-is
\sum_{k=1}^{n} k = \frac{n(n+1)}{2}
```

When a formula is wrong, the preview shows the error in place without affecting the rest of the document.
