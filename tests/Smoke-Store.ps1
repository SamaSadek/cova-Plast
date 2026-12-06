param([Parameter(Mandatory)][string]$BaseUrl)

$ErrorActionPreference = 'Stop'
$BaseUrl = $BaseUrl.TrimEnd('/')
if (([uri]$BaseUrl).Host -notin @('localhost', '127.0.0.1')) { throw 'Use a disposable loopback store.' }
if (-not $env:COVA_SMOKE_OWNER -or -not $env:COVA_SMOKE_PASSWORD) { throw 'Set disposable owner credentials in the test environment.' }

$guest = [IO.Path]::GetTempFileName()
$stranger = [IO.Path]::GetTempFileName()
$owner = [IO.Path]::GetTempFileName()
$staff = [IO.Path]::GetTempFileName()

function Request-Store($Jar, $Path, [hashtable]$Fields) {
    $curlArgs = @('-fsSL', '-b', $Jar, '-c', $Jar, '--max-time', '15')
    if ($Fields) {
        foreach ($key in $Fields.Keys) { $curlArgs += @('--data-urlencode', "$key=$($Fields[$key])") }
    }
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

function Submit-Store($Jar, $Path, $Page, [hashtable]$Fields) {
    $Fields['__RequestVerificationToken'] = Find-Field $Page '__RequestVerificationToken'
    Request-Store $Jar $Path $Fields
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
    Confirm-Match (Request-Store $guest '/products?q=Teal') 'Lyne Chair.*Teal' 'product search'
    Confirm-Match (Request-Store $guest '/products?q=does-not-exist') 'No products are available' 'empty search'
    Confirm-Match (Request-Store $guest '/products/lyne-chair-red') 'Add to cart' 'product details'
    Confirm-Status $stranger '/Admin' '302'
    'PASS Public routes, product search/details, contact placeholders and staff gate'

    $dashboard = Sign-In $owner $env:COVA_SMOKE_OWNER $env:COVA_SMOKE_PASSWORD
    Confirm-Match $dashboard 'Store overview' 'owner sign-in and statistics'
    $team = Request-Store $owner '/Admin/Team'
    $staffEmail = 'qa-staff@example.invalid'
    $staffPassword = 'Qa!' + [guid]::NewGuid().ToString('N')
    $team = Submit-Store $owner '/Admin/Team' $team @{ Email = $staffEmail; Password = $staffPassword }
    Confirm-Match $team 'Staff account created' 'add staff'
    Confirm-Match (Sign-In $staff $staffEmail $staffPassword) 'Store overview' 'staff sign-in'
    Confirm-Status $staff '/Admin/Shipping' '302'
    Confirm-Status $staff '/Admin/Team' '302'
    $profile = Request-Store $staff '/Admin/Profile'
    $newPassword = 'Qa!' + [guid]::NewGuid().ToString('N')
    $profile = Submit-Store $staff '/Admin/Profile' $profile @{ CurrentPassword = $staffPassword; NewPassword = $newPassword; ConfirmPassword = $newPassword }
    Confirm-Match $profile 'Password updated' 'profile password change'
    Confirm-Match (Sign-In $staff $staffEmail $newPassword) 'Store overview' 'sign-in with changed password'
    'PASS Owner and staff login, team creation, owner-only routes and password change'

    $catalog = Request-Store $owner '/Admin/Catalog'
    $catalog = Submit-Store $owner '/Admin/Catalog?handler=Create' $catalog @{
        'Input.Slug' = 'qa-chair'; 'Input.Sku' = 'QA-CHAIR'; 'Input.Name' = 'QA chair'; 'Input.ArabicName' = 'QA chair AR'
        'Input.Description' = 'Synthetic description'; 'Input.ArabicDescription' = 'Synthetic description AR'
        'Input.Photo' = 'lyne-teal-front.webp'; 'Input.OpeningStock' = '2'; 'Input.Published' = 'true'
    }
    Confirm-Match $catalog 'Product created' 'create product'
    $product = Request-Store $guest '/products/qa-chair'
    Confirm-Match $product '0\.00' 'placeholder price'
    $variant = Find-Field $product 'variantId'
    $catalog = Submit-Store $owner '/Admin/Catalog?handler=Update' $catalog @{
        id = $variant; price = '25000'; stockDelta = '1'; published = 'true'; name = 'Updated QA chair'
        arabicName = 'QA chair AR'; description = 'Updated description'; arabicDescription = 'Description AR'
    }
    Confirm-Match $catalog 'Product updated' 'save catalog edits'
    $product = Request-Store $guest '/products/qa-chair'
    Confirm-Match $product 'Updated QA chair' 'public title update'
    Confirm-Match $product '250\.00' 'public price update'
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
    $cart = Submit-Store $guest '/Cart?handler=Update' $cart @{ variantId = $variant; quantity = '2' }
    Confirm-Match $cart 'value="2"' 'cart quantity update'
    $cart = Submit-Store $guest '/Cart?handler=Remove' $cart @{ variantId = $variant }
    Confirm-Match $cart 'Your cart is empty' 'cart remove'
    $product = Request-Store $guest '/products/qa-chair'
    $cart = Submit-Store $guest '/Cart?handler=Add' $product @{ variantId = $variant; quantity = '2' }
    $checkout = Request-Store $guest '/Checkout'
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
    $quote = Submit-Store $guest '/Checkout' $checkout $address
    Confirm-Match $quote '600\.00' 'initial quote includes one EGP 100 fee'
    $shipping = Request-Store $owner '/Admin/Shipping'
    $shipping = Submit-Store $owner '/Admin/Shipping' $shipping @{ Fee = '12500' }
    Confirm-Match $shipping 'Delivery fee saved' 'delivery fee edit'
    $address.Confirmation = Find-Field $quote 'Confirmation'
    $quote = Submit-Store $guest '/Checkout' $quote $address
    Confirm-Match $quote 'updated quote' 'stale delivery requote'
    Confirm-Match $quote '625\.00' 'updated delivery total'
    $address.Confirmation = Find-Field $quote 'Confirmation'
    $confirmed = Submit-Store $guest '/Checkout' $quote $address
    $number = [regex]::Match($confirmed, 'CP-[A-F0-9]{20}').Value
    if (-not $number) { throw 'Private confirmation reference missing.' }
    Confirm-Match $confirmed '625\.00' 'order confirmation total'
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
