#!/bin/bash
# snacks.sh <command> <folder>: how the photos of the snacks were taken. The command gets the method and its one argument, and calls that method of Things.cs in the running game.
call="$1"; P="$2"; LIGHT="1.0,-0.5,0.75,0.9,0.45,0.95"
GROUP="fizz@-0.345,0,-0.05,-12;popcorn@-0.165,0,-0.06,8,0,0,1.12;slush red@0.045,0,-0.07,16;slush blue@0.165,0,-0.03,-10;pouch@0.325,0,-0.05,-10,-6;boat@-0.03,0,0.12,-16;dog@-0.03,0.002,0.12,-16;doughnut 0@0.145,0.021,0.115,10;doughnut 1@0.262,0.021,0.10,60;doughnut 2@0.206,0.0585,0.112,-30,-7;pretzel@-0.22,0.008,0.14,-14;chocolate@0.385,0.010,0.10,-28;gummy@0.30,0.0075,0.175,0,0,0,0.0125,e02030;gummy@0.335,0.0075,0.165,0,0,0,0.0125,2f9a35;gummy@0.352,0.0075,0.195,0,0,0,0.0125,f0a010"
"$call" Take "$P/snack-group.png|2048|1024|0.02,0.42,1.62|0.02,0.085,0|21|$LIGHT|$GROUP|below"
for one in "popcorn|0,0.36,1.5|0,0.108,0|10.5|popcorn@0,0,0,8" "red|0,0.30,1.5|0,0.108,0|10.5|slush red@0,0,0,16" "blue|0,0.30,1.5|0,0.108,0|10.5|slush blue@0,0,0,-10" "fizz|0,0.30,1.5|0,0.108,0|10.5|fizz@0,0,0,-8"; do
  IFS='|' read -r name from to fov what <<< "$one"; "$call" Take "$P/snack-$name.png|900|900|$from|$to|$fov|$LIGHT|$what"; done
"$call" Seller "$P/snack-seller.png|900|900|0,1.86,3.4|0,1.62,0|17|$LIGHT|6,-10,1"
