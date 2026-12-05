#!/usr/bin/env python3
"""Détecte les numéros de phase en double dans Autotest.cs (une collision relance des phases en boucle)."""
import re, sys, collections
s = open('Autotest.cs', encoding='utf-8').read()
n = collections.Counter(re.findall(r'(?:else )?if \(phase == (\d+)', s))
d = [k for k, v in n.items() if v > 1]
if d:
    print('Phases en double dans Autotest.cs :', ', '.join(sorted(d, key=int))); sys.exit(1)
print('Autotest : numéros de phase uniques (' + str(len(n)) + ')')
