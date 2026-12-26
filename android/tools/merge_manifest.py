"""Adds a flavour's permissions and components to the main manifest (what Gradle does in the full build)."""
import os, sys, xml.etree.ElementTree as ET
main, extra, out = sys.argv[1:4]
A = '{http://schemas.android.com/apk/res/android}'; ET.register_namespace('android', A[1:-1])
t = ET.parse(main); r = t.getroot(); r.set('package', 'com.zowada.app')
if os.path.exists(extra):
    e = ET.parse(extra).getroot()
    for i, n in enumerate(x for x in e if x.tag != 'application'): r.insert(i, n)
    for n in e.find('application'): r.find('application').append(n)
t.write(out, encoding='utf-8', xml_declaration=True)
