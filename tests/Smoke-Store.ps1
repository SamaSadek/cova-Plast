param([Parameter(Mandatory)][string]$BaseUrl)

$ErrorActionPreference = 'Stop'
$BaseUrl = $BaseUrl.TrimEnd('/')
if (([uri]$BaseUrl).Host -notin @('localhost', '127.0.0.1')) { throw 'Use a disposable loopback store.' }
if (-not $env:COVA_SMOKE_OWNER -or -not $env:COVA_SMOKE_PASSWORD) { throw 'Set disposable owner credentials in the test environment.' }

$guest = [IO.Path]::GetTempFileName()
$stranger = [IO.Path]::GetTempFileName()
$owner = [IO.Path]::GetTempFileName()
$staff = [IO.Path]::GetTempFileName()

function Request-Store($Jar, $Path, [hashtable]$Fields, $PhotoField, $PhotoPath) {
    $curlArgs = @('-fsSL', '-b', $Jar, '-c', $Jar, '--max-time', '15')
    if ($Fields) {
        foreach ($key in $Fields.Keys) {
            $curlArgs += @($(if ($PhotoPath) { '--form-string' } else { '--data-urlencode' }), "$key=$($Fields[$key])")
        }
    }
    if ($PhotoPath) { $curlArgs += @('--form', "$PhotoField=@$PhotoPath") }
    $result = (curl.exe @curlArgs "$BaseUrl$Path") -join [Environment]::NewLine
    if ($LASTEXITCODE -ne 0) { throw "HTTP request failed: $Path" }
    $result
}

function Find-Field($Markup, $Name) {
    $element = [regex]::Match($Markup, '<input[^>]+name="' + [regex]::Escape($Name) + '"[^>]*>').Value
    $value = [regex]::Match($element, 'value="([^"]+)"').Groups[1].Value
    if (-not $value) { throw "Missing form value: $Name" }
    [Net.WebUtility]::HtmlDecode($value)
}

function Submit-Store($Jar, $Path, $Page, [hashtable]$Fields, $PhotoField, $PhotoPath) {
    $Fields['__RequestVerificationToken'] = Find-Field $Page '__RequestVerificationToken'
    Request-Store $Jar $Path $Fields $PhotoField $PhotoPath
}

function Confirm-Match($Markup, $Needle, $Check) {
    if ($Markup -notmatch $Needle) { throw "Failed: $Check" }
}

function Sign-In($Jar, $Name, $Password) {
    Submit-Store $Jar '/StaffLogin' (Request-Store $Jar '/StaffLogin') @{ Username = $Name; Password = $Password }
}

function Confirm-Status($Jar, $Path, $Expected) {
    $actual = curl.exe -sS -b $Jar -o NUL -w '%{http_code}' "$BaseUrl$Path"
    if ($actual -ne $Expected) { throw "Expected HTTP $Expected for $Path. Got $actual." }
}

try {
    $pages = @('/', '/products', '/about', '/contact', '/terms', '/privacy')
    foreach ($path in $pages) { Confirm-Match (Request-Store $guest $path) 'lang="en" dir="ltr"' "English $path" }
    $contact = Request-Store $guest '/contact'
    Confirm-Match $contact 'Email coming soon' 'empty public contact'
    if ($contact -match 'mailto:') { throw 'Unexpected public email link.' }
    Confirm-Match (Request-Store $guest '/products?q=Teal') 'Lyne Chair' 'product search'
    Confirm-Match (Request-Store $guest '/products?q=does-not-exist') 'No products are available' 'empty search'
    Confirm-Match (Request-Store $guest '/products/lyne-chair-red') 'Red[^<]*Dark base' 'legacy chair redirects to finish'
    Confirm-Match (Request-Store $guest '/products/lyne-table?sku=LYNE-TABLE-GREY') 'lyne-table-grey.webp' 'table selection'
    Confirm-Match (Request-Store $guest '/products/lyne-chair-dark-base?sku=LYNE-CHAIR-YELLOW-DARK') 'lyne-yellow-charcoal-three-quarter.webp' 'dark chair base selection'
    Confirm-Match (Request-Store $guest '/products/lyne-chair-light-base?sku=LYNE-CHAIR-YELLOW-LIGHT') 'lyne-yellow-white-three-quarter.webp' 'light chair base selection'
    Confirm-Match (Request-Store $guest '/products/lyne-set?sku=LYNE-SET-RED') 'lyne-set-dark-base' 'dark set selection'
    Confirm-Status $stranger '/Admin' '302'
    'PASS Public routes, product search/details, contact placeholders and staff gate'

    $dashboard = Sign-In $owner $env:COVA_SMOKE_OWNER $env:COVA_SMOKE_PASSWORD
    Confirm-Match $dashboard 'Store overview' 'owner sign-in and statistics'
    $team = Request-Store $owner '/Admin/Team'
    $staffEmail = 'qa-staff@example.invalid'
    $staffUsername = 'qa-staff'
    $staffPassword = 'Qa!' + [guid]::NewGuid().ToString('N')
    $team = Submit-Store $owner '/Admin/Team' $team @{ Username = 'qa-staff@'; Password = $staffPassword }
    Confirm-Match $team 'Enter a valid email address' 'reject malformed email'
    $team = Submit-Store $owner '/Admin/Team' $team @{ Username = $staffEmail; Password = $staffPassword }
    Confirm-Match $team 'Staff account created' 'add staff with email'
    Confirm-Match (Sign-In $staff $staffEmail $staffPassword) 'Store overview' 'staff email sign-in'
    $team = Submit-Store $owner '/Admin/Team' $team @{ Username = $staffUsername; Password = $staffPassword }
    Confirm-Match $team 'Staff account created' 'add staff with username only'
    Confirm-Match (Sign-In $staff $staffUsername $staffPassword) 'Store overview' 'staff username sign-in'
    Confirm-Status $staff '/Admin/Shipping' '302'
    Confirm-Status $staff '/Admin/Team' '302'
    $profile = Request-Store $staff '/Admin/Profile'
    $newPassword = 'Qa!' + [guid]::NewGuid().ToString('N')
    $profile = Submit-Store $staff '/Admin/Profile' $profile @{ CurrentPassword = $staffPassword; NewPassword = $newPassword; ConfirmPassword = $newPassword }
    Confirm-Match $profile 'Password updated' 'profile password change'
    Confirm-Match (Sign-In $staff $staffUsername $newPassword) 'Store overview' 'sign-in with changed password'
    'PASS Owner login, staff creation and sign-in by username or email, owner-only routes and password change'

    $catalog = Request-Store $owner '/Admin/Catalog'
    $catalog = Submit-Store $owner '/Admin/Catalog?handler=Create' $catalog @{
        'Input.Name' = 'QA chair'; 'Input.ArabicName' = 'QA chair AR'
        'Input.OptionName' = 'Charcoal'; 'Input.ArabicOptionName' = 'فحمي'
        'Input.Description' = 'Synthetic description'; 'Input.ArabicDescription' = 'Synthetic description AR'
        'Input.OpeningStock' = '2'; 'Input.Published' = 'true'
    } 'Input.Photo' (Join-Path $PSScriptRoot '../src/Store.Web/wwwroot/images/lyne-teal-front.webp')
    Confirm-Match $catalog 'Product created' 'create product'
    $product = Request-Store $guest '/products/qa-chair'
    $cover = [regex]::Match($product, '/product-photos/[a-f0-9]{32}\.webp').Value
    if (!$cover) { throw 'Uploaded cover missing from the product page.' }
    curl.exe -fsS -o NUL "$BaseUrl$cover"
    if ($LASTEXITCODE -ne 0) { throw 'Uploaded cover could not be downloaded.' }
    Confirm-Match $product '<p>Price coming soon</p>' 'unpriced product status'
    $arabicListing = [Net.WebUtility]::HtmlDecode((Request-Store $guest '/products?q=QA%20chair&lang=ar-EG'))
    Confirm-Match $arabicListing 'class="card-finish">فحمي</p>' 'Arabic card finish'
    Confirm-Match $arabicListing 'class="card-price">السعر قريبًا</p>' 'Arabic card shows the unpriced status'
    if ($arabicListing -match '<bdi>0\.00</bdi>') { throw 'The unpriced product card displays a zero price.' }
    Confirm-Match $product '<p>Charcoal</p>' 'new product finish'
    $productCard = [regex]::Matches($catalog, '(?s)<details class="order-card product-card".*?</details>') |
        Where-Object { $_.Value -match '<strong>QA chair</strong>' } | Select-Object -First 1
    $variant = Find-Field $productCard.Value 'id'
    $catalog = Submit-Store $owner '/Admin/Catalog?handler=Update' $catalog @{
        id = $variant; price = '250.50'; stockDelta = '1'; published = 'true'; name = 'Updated QA chair'
        optionName = 'Matte charcoal'; arabicOptionName = 'فحمي مطفي'
        arabicName = 'QA chair AR'; description = 'Updated description'; arabicDescription = 'Description AR'
    } 'photo' (Join-Path $PSScriptRoot '../src/Store.Web/wwwroot/images/lyne-teal-rear.webp')
    Confirm-Match $catalog 'Product updated' 'save catalog edits'
    $product = Request-Store $guest '/products/qa-chair'
    Confirm-Match $product 'Updated QA chair' 'public title update'
    Confirm-Match $product '250\.50' 'public price update'
    $replacement = [regex]::Match($product, '/product-photos/[a-f0-9]{32}\.webp').Value
    if (!$replacement -or $replacement -eq $cover) { throw 'Replacement cover missing from product page.' }
    curl.exe -fsS -o NUL "$BaseUrl$replacement"
    if ($LASTEXITCODE -ne 0) { throw 'Replacement cover could not be downloaded.' }
    $content = Request-Store $owner '/Admin/Content'
    $copy = @{
        action = 'draft'; 'Input.AboutEnglish' = 'QA about text'; 'Input.AboutArabic' = 'QA Arabic about text'
        'Input.PublicEmail' = 'contact@example.invalid'; 'Input.ContactsEnglish' = 'QA contact details'
        'Input.ContactsArabic' = 'QA Arabic contact details'; 'Input.EmailPlaceholderEnglish' = 'Email coming soon'
        'Input.EmailPlaceholderArabic' = 'QA Arabic email placeholder'; 'Input.ContactsPlaceholderEnglish' = 'Contact details coming soon'
        'Input.ContactsPlaceholderArabic' = 'QA Arabic contact placeholder'
    }
    $content = Submit-Store $owner '/Admin/Content' $content $copy
    Confirm-Match $content 'Draft saved' 'save content draft'
    if ((Request-Store $guest '/contact') -match 'contact@example\.invalid') { throw 'Draft leaked to storefront.' }
    $copy.action = 'publish'
    $content = Submit-Store $owner '/Admin/Content' $content $copy
    Confirm-Match $content 'Pages published' 'publish content'
    Confirm-Match (Request-Store $guest '/contact') 'mailto:contact@example\.invalid' 'published contact'
    Confirm-Match (Request-Store $guest '/about') 'QA about text' 'published about'
    'PASS Product creation and edits, placeholder price, CMS drafts and publication'

    $cart = Submit-Store $guest '/Cart?handler=Add' $product @{ variantId = $variant }
    Confirm-Match $cart 'Updated QA chair' 'cart add'
    Confirm-Match $cart 'class="cart-option">Matte charcoal</p>' 'cart shows the edited finish'
    Confirm-Match $cart ([regex]::Escape($replacement)) 'cart product photo'
    Confirm-Match $cart 'Increase quantity' 'cart increment control'
    $cart = Submit-Store $guest '/Cart?handler=Update' $cart @{ variantId = $variant; quantity = '2' }
    Confirm-Match $cart '<output[^>]*>2</output>' 'cart quantity update'
    Confirm-Match $cart 'class="cart-count" aria-hidden="true">2</span>' 'header counts total cart quantity'
    Confirm-Match $cart 'cart-line-total"><strong>501\.00 EGP' 'cart line total'
    Confirm-Match $cart '<dd><strong>501\.00 EGP' 'cart subtotal'
    $cart = Submit-Store $guest '/Cart?handler=Update' $cart @{ variantId = $variant; quantity = '1' }
    Confirm-Match $cart 'cart-line-total"><strong>250\.50 EGP' 'cart decrement total'
    $cart = Submit-Store $guest '/Cart?handler=Remove' $cart @{ variantId = $variant }
    Confirm-Match $cart 'Your cart is empty' 'cart remove'
    Confirm-Match $cart 'class="cart-count" aria-hidden="true">0</span>' 'header count resets after removing the last item'
    $product = Request-Store $guest '/products/qa-chair'
    $cart = Submit-Store $guest '/Cart?handler=Add' $product @{ variantId = $variant; quantity = '2' }
    $checkout = Request-Store $guest '/Checkout'
    Confirm-Match $checkout 'class="checkout-summary"' 'checkout order summary'
    Confirm-Match $checkout ([regex]::Escape($replacement)) 'checkout item thumbnail'
    Confirm-Match $checkout '<span>Qty 2</span>' 'checkout shows the ordered quantity'
    Confirm-Match $checkout '100\.00 EGP' 'delivery fee is shown before entering an address'
    Confirm-Match $checkout '601\.00 EGP' 'initial total is shown before entering an address'
    Confirm-Match $checkout 'Place order' 'checkout can be submitted directly'
    if ($checkout -match '>Review order<') { throw 'Checkout still requires a separate review step.' }
    $address = @{
        'Input.Name' = 'QA Shopper'; 'Input.Phone' = '01000000000'; 'Input.Governorate' = 'Aswan'
        'Input.City' = 'QA Village'; 'Input.Address' = 'Synthetic QA delivery address'; 'Input.Country' = 'EG'
    }
    $address.language = 'ar-EG'
    $checkout = Submit-Store $guest '/Checkout' $checkout $address
    Confirm-Match $checkout 'lang="ar" dir="rtl"' 'checkout Arabic switch'
    Confirm-Match $checkout 'QA Village' 'checkout preserves address'
    $address.language = 'en-EG'
    $checkout = Submit-Store $guest '/Checkout' $checkout $address
    Confirm-Match $checkout 'lang="en" dir="ltr"' 'checkout English switch'
    $address.Remove('language')
    $address.Confirmation = Find-Field $checkout 'Confirmation'
    $shipping = Request-Store $owner '/Admin/Shipping'
    $shipping = Submit-Store $owner '/Admin/Shipping' $shipping @{ Fee = '125' }
    Confirm-Match $shipping 'Delivery fee saved' 'delivery fee edit'
    $quote = Submit-Store $guest '/Checkout' $checkout $address
    Confirm-Match $quote 'updated quote' 'stale delivery requote'
    Confirm-Match $quote '626\.00' 'updated delivery total'
    $freshCheckout = Request-Store $guest '/Checkout'
    Confirm-Match $freshCheckout '626\.00' 'fresh checkout shows the new delivery total'
    $address.Confirmation = Find-Field $freshCheckout 'Confirmation'
    $confirmed = Submit-Store $guest '/Checkout' $freshCheckout $address
    $number = [regex]::Match($confirmed, 'CP-[A-F0-9]{20}').Value
    if (-not $number) { throw 'Private confirmation reference missing.' }
    Confirm-Match $confirmed '626\.00' 'order confirmation total'
    Confirm-Status $stranger "/Order/$number" '404'
    'PASS Cart changes, bilingual checkout, delivery requote and private guest order'

    $orders = Request-Store $owner "/Admin/Orders?q=$number"
    Confirm-Match $orders $number 'pending search'
    $orderId = Find-Field $orders 'id'
    foreach ($stage in @('Confirmed','Packed','Shipped','Delivered')) {
        $orders = Submit-Store $owner '/Admin/Orders?handler=Transition' $orders @{ id = $orderId; target = $stage }
        Confirm-Match $orders $stage "fulfillment $stage"
    }
    Confirm-Match $orders 'Cash due' 'delivery independent of cash collection'
    $orders = Submit-Store $owner '/Admin/Orders?handler=Collect' $orders @{ id = $orderId; reference = 'QA-CASH' }
    Confirm-Match $orders 'Collected' 'cash collection'
    $orders = Submit-Store $owner '/Admin/Orders?view=past&handler=Revoke' $orders @{ id = $orderId }
    Confirm-Status $guest "/Order/$number" '404'
    'PASS Pending order search, fulfillment, cash collection, and guest access revocation'
}
finally {
    Remove-Item -LiteralPath $guest,$stranger,$owner,$staff -ErrorAction SilentlyContinue
}
