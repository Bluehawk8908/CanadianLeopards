# Canadian Leopards for Gunner, HEAT, PC!

![A column of C1s ready to march](https://i.imgur.com/UE1ipHA.jpeg)  
  
This mod firstly overhauls the German Leopard 1A3 series of main battle tanks to represent Leopard C1s at CFB Lahr under the 4th Canadian Mechanized Brigade Group. This includes replacing the gunner's primary sight with an approximation of the SABCA Cobelda fire control system, adding a laser rangefinder and automatic lead calculation; enforcing the use of the PZB-200 night sight; replacing the MG3 machine-guns with the C6 (FN MAG, known to the Americans as the M240); alternating the suite of ammunition; removing and replacing decals, including troop callsigns on the turrets; and last but not least, replacing German crew voices with English ones following Canadian crew commands. Additionally, the A1A1 and 1A4 Leopards with their cast turrets are used as a basis for representing the post-Cold War Leopard C2, complete with EMES-18 gunner's sight with thermal channel and improved stabilizers. Leopard 2s are upgraded on the basis of firstly an ahistorical 2A3 in Canadian service in the 80s, with 4th CMBG markings and all the same ammo and armour as its German counterpart, and secondly 2A4s in Canadian service circa 2010s without the additional modular armour of the 2A4M - benefiting from C-Tech armour and a more robust sabot round (DM53).

Ammunition options are: "historical" per Canadian armour in the 80s (APDS or APFSDS and HESH only, challenging to use!), "American" (M774 APFSDS and M456A2 HEAT only), or "German" for the default German ammunitions (Sabot, HEAT and HESH). When using the Canadian loadout, DM23 in the C1 is replaced with C76 (performing on par with FP105), DM13 becomes C35, and DM512 is L35. For the C2, sabot is upgraded to C127.  

Cosmetic options allow the player to keep the default German base coat of "Gelboliv" (yellow-olive), which despite its name appears rather gray; or apply a NATO CARC Green colour on the C2s. The C1 comes in olive drab. Additionally the chances that some vehicles appear in NATO "three-colour" camouflage can be disabled. Maple leaves and callsigns may be outlined in white or kept simply black. NATO unit symbols may be worn, as they appear in some period photos on the bottom left corner of the upper front plate and rear tool box, designating an armoured battalion marked 'X 4' (for the 4th Brigade). Additionally a Military Load Classification number of 46 (60 for the Leopard 2s) is sometimes worn on the hull front or right fender, available in white outline or plain black. These two additions may be disabled in the config file. The 2A3 and 2A4 have a green undercoat standard. The 2A4 has the option to be marked with friendly chevrons (white or gold) which appear high-contrast in thermal sights, and a desert tan paint scheme with matching camo netting to replace NATO three-colour (with black chevrons if enabled). The Leo 2 may retain the 4th CMBG marker, wear a generic armoured unit symbol, or have nothing at all on the left fender.

Version 1.4 added the option to convert West German M113 APCs and infantry into Canadian assets, toggleable in the config. Toggling "additional decals" with remove the MLC number and NATO map symbols from the APC hull. 1.5 contributes a new model for the C1A1 rifle (FN FAL), and field dressings, which were often taped onto the webbing at the left shoulder.

The C1's Cobelda sight has two magnification levels and when you apply lead, the camera will seem to jump ahead to where the gun is aiming, while the graticule lags behind to remain on the moving target. When you fire then, the tracer will seem to precede the target and curve into it as you pan across. The lead will not update in real time however, so if the target changes direction or speed, you will need to dump lead, track and lase again to re-acquire the firing solution.   

The C2's EMES-18 sight is nearly identical in appearance and function to the EMES-15 seen on the Leopard 2 family. It has a very narrow field of view with a single magnification in the day channel, while the thermal channel has a WFOV for scanning and NFOV for fine aiming. Dynamic lead allows you to maintain a track on a moving target of changing speed or direction and fire confidently. However be aware, if the distance to the target is changing quickly, you will need to dump and relase. Like the Leo 1a4 or Leo2, the C2's EMES-18 requires you to press and hold the lase button (E by default) or the dedicated lead button (capslock by default) in addition to the palm switches (right mouse by default). Displays for readiness to fire, range, and ammunition indexed are displayed along the top of the sight instead of at the bottom.

As of version 2.1, new voice assets and logic for structuring commands and responses between crewmen have been added to replace the American crew voices previously used, but this change can be reverted with an option in the config file. Research for these voice lines came predominantly from B-GL-393-009/FP-001 *Theory of Armoured Gunnery* pt. 2, "Leopard C2 Application of Fire" (English ed.), (Gagetown, NB: Armour School, Department of National Defence, 2004).

***Installation***  
This mod requires MelonLoader and is intended to be used with Version 0.6.1!
This mod does NOT require the Vehicle Preloader or Texture Loader.

To install from the ZIP file, extract the "CanadianLeopards.dll" file and the "CanadianLeopards" folder into the /mods/ folder. If done correctly, there should only be Unity Engine asset bundles (appearing as files without extensions) in the /mods/CanadianLeopards/ directory, while the DLL file is separate.

***Acknowledgements***  
Programming: Bluehawk  
Texture work: Agentgummby  
Original models EMES-18, C1A1 and field dressing: Bluehawk  
Modified M240, C2 turret, camo netting etc. by Bluehawk, based on original GHPC assets by Radian Simulations  
Voice acting: Bluehawk

This mod does not copy or incorporate any material wholesale from other modders not named above, but greatly utilized the availability of the source code written by [ATLAS](https://github.com/thebeninator), [RoyZ](https://github.com/RoyZ-iwnl) and [Andrix](https://github.com/Andrix44/) as learning tools. Their contributions to the GHPC modding scene are enormous, as are utilities like [UnityExplorer](https://github.com/sinai-dev/UnityExplorer).

***Known Issues***  
- There may be compatibility problems with other mods that modify Leopards.  

**Changelog**  
1.0 - Base release  
1.1 - Hotfix   
1.2 - Added tactical symbols and MLC number  
1.3 - C1s based on the Leopard 1A3 added to the Grafenwöhr showcase  
1.3.1 - Compatibility patch for GHPC 20260507  
1.4 - Added Canadian APCs and infantry, improved Leopard primary sight reticles  
1.4.1 - Proper error-handling for missing textures  
1.4.2 - Code and asset cleanup  
1.5 - C1A1 (FN FAL) and field dressing models added to infantry  
1.5.1 - Compatibility patch for GHPC 20260814  
1.6 - C6 (FN MAG) model to replace M240C  
1.7 - Updated GPS reticle and auto-lead behaviour  
1.7.1 - Added configuration options to omit certain Leopard variants from conversion  
1.8 - Compatibility patch for GHPC 20261014, and Leopard C2s added  
2.0 - Added Leopard 2 variants, modified turret for the C2, C6 coax appears properly in AAR x-ray view  
2.1 - Added new voice lines for Canadian crew communication  
2.1.1 - Hotfix for GHPC 20261130  
2.1.2 - Volume control for crew voices, various cleanup  
2.1.3 - Added support for snow effects  
 
![Infantry on the move](https://i.imgur.com/XB1gVrA.jpeg)  
![Viewing a T-55 through the gunner's sight at point-blank range!](https://imgur.com/HnYQuyk.jpeg) 
![A troop of Leopard 2s cover an advancing platoon](https://i.imgur.com/9P9LvvU.jpeg)

