#!/bin/bash
# the driving range (hole 19) for courses: export_ranges.sh <site> <course id>...  (Troy Burne's ships in Resources/troy)
# each course's exporters run for the range only (GGHOLES=18) into a scratch folder, and only its h19 files are copied in
SITE=$1; shift; R=$(dirname "$0"); export GGTREES=$SITE/unity/Assets/Resources/trees GGHOLES=18
for CID in "$@"; do
  T=/tmp/rangex/$CID; rm -rf $T; mkdir -p $T; export GGCOURSE=$CID; ok=1
  for e in course look slope trees far built range; do node $R/export_$e.js "$SITE" $T $CID > $T/log_$e.txt 2>&1 || { ok=0; echo "FAIL $CID $e"; }; done
  if [ -f $T/h19_range.json ] && [ $ok = 1 ]; then cp $T/h19* "$SITE/unity/Assets/Courses/$CID/"; echo "ok $CID $(ls $T/h19* | wc -l) files"; else echo "skip $CID"; fi
done
