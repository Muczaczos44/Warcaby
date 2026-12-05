1. Opis ogólny projektu

Projekt stanowi trójwymiarową, wieloosobową grę strategiczną typu PVP (Player vs
Player) opartą na zasadach warcabów. Rozgrywka toczy się pomiędzy dwoma graczami
wcielającymi się w przeciwne strony konfliktu: Białe (Pingwiny – Host) oraz Czarne
(Foki – Klient).

Ze względu na wybór silnika Unity, zamiast sugerowanego dla Unreal Engine
rozwiązania AdvancedSteamSessions, warstwa sieciowa została zrealizowana w
oparciu o oficjalny stos technologiczny Unity Gaming Services (UGS) oraz Netcode for
GameObjects (NGO) (wykorzystujący Unity Lobby oraz Unity Relay). Pozwala to na
bezproblemowe wyszukiwanie serwerów i rozgrywkę przez Internet.

Ważne:
Przy pierwszym uruchomieniu zaakceptować komunikat Zapory systemu Windows.
Nawiązanie połączenia (Multiplayer)
1. Tworzenie serwera (Host): W menu głównym wpisujemy nazwę pokoju w polu
tekstowym (w przypadku pozostawienia pustego pola przypisywana jest nazwa
domyślna) i kliknij przycisk tworzenia lobby. Aplikacja automatycznie zarejestruje
pokój w chmurze i utworzy tunel połączenia Relay.
2. Dołączanie do gry (Klient): Drugi gracz klika przycisk odświeżania listy serwerów
w wyszukiwarce, a następnie wybiera z listy utworzony pokój [1/2].
3. Potwierdzenie gotowości i start: Po dołączeniu drugiego gracza na ekranie obu
uczestników pojawia się przycisk READY. Po zaznaczeniu gotowości przez obu
graczy rozpoczyna się 3-sekundowe odliczanie, po którym odblokowuje się
plansza.

Tryb testowy (Singleplayer / Hot-Seat)
• Będąc w menu głównym, naciśnij klawisz P na klawiaturze. Gra natychmiast
przełączy się w lokalny tryb testowy dla dwóch stron na jednym komputerze,
umożliwiając weryfikację mechanik bez połączenia sieciowego.

2. Opis funkcjonalności

Menu główne i wyszukiwarka serwerów (ServerBrowserUI.cs, LobbyManager.cs,
RelayManager.cs)
• Automatyczne, anonimowe uwierzytelnianie gracza w usłudze Unity
Authentication przy starcie aplikacji.
• Dynamiczna wyszukiwarka aktywnych pokoi wyświetlająca nazwę serwera oraz
aktualną liczbę połączonych graczy.
• Obsługa tworzenia nowej sesji (Host) oraz dołączania do istniejącej (Client) za
pomocą kodów alokacji Unity Relay.

Poczekalnia (Lobby) i system gotowości
Do momentu dołączenia drugiego gracza interakcja z planszą jest zablokowana, a na
ekranie wyświetlany jest komunikat oczekiwania.
• Po nawiązaniu połączenia przez obu uczestników aktywuje się synchronizowany
sieciowo (NetworkVariable) system gotowości:
o kliknięcie przycisku READY zmienia jego kolor na zielony i informuje
drugiego gracza o gotowości,
o ponowne kliknięcie odznacza gotowość (również w trakcie trwania
odliczania, co natychmiast zatrzymuje i resetuje licznik),
o gdy obaj gracze mają status gotowości, uruchamiane jest widoczne na
ekranie 3-sekundowe odliczanie, po którym następuje właściwy start
rozgrywki.

Mechanika rozgrywki
• Podział ról i tury: Host steruje białymi pionkami (Pingwiny) i rozpoczyna partię;
Klient steruje czarnymi pionkami (Foki).
• Autorytatywna walidacja ruchów: Każdy ruch zgłaszany jest przez gracza do
serwera (ServerRpc), który weryfikuje poprawność tury oraz zgodność ruchu z
zasadami warcabów, a następnie synchronizuje stan planszy u obu graczy
(ClientRpc).
• Sterowanie Drag & Drop: Chwytanie pionków oparte jest na rzutowaniu
promienia z kamery na płaszczyznę szachownicy (Plane.Raycast) z
konfigurowalnym promieniem tolerancji (pickRadius) oraz płynną animacją
uniesienia i kołysania pionka podczas przeciągania.

Zakończenie rozgrywki i powrót do menu
• Po każdym ruchu system zlicza pozostałe pionki obu stron. Gdy jeden z graczy
straci wszystkie pionki, rozgrywka zostaje zatrzymana.
• Na ekranie każdego z graczy wyświetlany jest spersonalizowany komunikat
podsumowujący wynik: YOU WON dla zwycięzcy oraz YOU LOST dla
przegranego.
• Po upływie 5 sekund sesja sieciowa zostaje automatycznie zamknięta, plansza
wraca do ustawienia początkowego, a gracze są przenoszeni z powrotem do
menu głównego.

3. Spis użytych assetów, pakietów i pluginów

Pakiety i pluginy Unity (Unity Package Manager)
• Netcode for GameObjects (com.unity.netcode.gameobjects) – synchronizacja
stanu gry, komunikacja RPC oraz zmienne sieciowe (NetworkVariable).
• Unity Transport (com.unity.transport) – warstwa transportowa obsługująca
połączenia sieciowe.
• Unity Services Core (com.unity.services.core) – inicjalizacja usług chmurowych
Unity.
• Authentication (com.unity.services.authentication) – anonimowe logowanie
graczy do usług sieciowych.
• Lobby (com.unity.services.lobby) – tworzenie, przechowywanie i wyszukiwanie
aktywnych pokoi gry.
• Relay (com.unity.services.relay) – zestawianie bezpośrednich połączeń P2P
między graczami za NAT bez przekierowania portów.
• TextMeshPro (com.unity.textmeshpro) – renderowanie elementów tekstowych
interfejsu użytkownika (UI).

Assety 3D i prefaby
• Modele pionków podstawowych: Pingwin (strona biała) oraz Foka (strona
czarna) . Modele własne wykonane przez zespół w Blenderze.
• Modele damek: PingwinDamka oraz FokaDamka (warianty modeli wyposażone
w korony) Modele własne wykonane przez zespół w Blenderze.
• Model szachownicy i otoczenia: plansza do gry 8x8. Model własne wykonane
przez zespół w Blenderze.

4. Wykorzystanie narzędzi AI w procesie przygotowania projektu

W trakcie realizacji projektu wykorzystano model językowy Gemini jako wsparcie
programistyczne w następującym zakresie:
1. Pomoc przy pisaniu skryptów C#,
2. Debugowanie i usprawnienia UX, (dodanie lokalnego trybu testowego Hot-Seat
(klawisz P) oraz wizualizacji siatki kalibracyjnej w edytorze (OnDrawGizmos,
klawisz O).

Zakres prac wykonanych członków zespołu:

Gerard Kowala (gkowala@edu.cdv.pl / 30922)
Research z budowy gry opartej na rozgrywcę sieciowej w unity, przygotowanie silnika
oraz odpowiednich pluginów, przygotowanie i konfiguracja modeli 3D oraz prefabów (w
tym dopasowanie skali i punktów podparcia/pivotów), budowa sceny i interfejsu
użytkownika w edytorze Unity, konfiguracja projektu i usług Lobby/Relay w panelu Unity
Cloud, przeprowadzenie testów jedno- i wieloosobowych oraz kompilacja wersji
wykonywalnej (Build).

Paulina Graczkowska (pgraczkowska@edu.cdv.pl / 30940)
Przygotowanie zoptymalizowanych obiekty 3D (pionki - pingwin i foka) low poly w
Blenderze. Zaproponowałam idee gry oraz jej prezentację graficzną biorąc pod uwagę
nasze kompetencje.

Jan Knasiecki (jknasiecki@edu.cdv.pl / 30933)
W projekcie odpowiadał za oprawę 3D w stylu PSX w programie Blender. Wykonał
tekstury dla dostarczonych modeli foki i pingwina (po dwie wersje każdego), celowo
obniżając rozdzielczość grafik HD w celu uzyskania efektu pixel artu. Stworzył również od
podstaw model 3D planszy do warcabów oraz przygotowałem dla niej tekstury.
